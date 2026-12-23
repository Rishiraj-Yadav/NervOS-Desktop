using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CompanionFixture;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Application.Settings;
using NervOS.Core.Agents;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Security;
using Xunit;
using static NervOS.IntegrationTests.CandidateAccessibilityTests;

namespace NervOS.IntegrationTests;

public sealed partial class QueueTests
{
    private AgentEngine Linked(ICompanionClient client, TimeProvider? clock = null)
    {
        var engine = new AgentEngine(store, new WindowsCredentials(root), cloud, companion: client, clock: clock);
        engine.Restore();
        return engine;
    }

    private sealed class ManualClock : TimeProvider
    {
        public long Now;
        public override long GetTimestamp() => Now;
        public void Expire() => Now += TimestampFrequency * 121;
    }

    private sealed class Peer(string fault = "", bool remote = false) : ICompanionClient, ICompanionChannel
    {
        public readonly string Address = "nervos://127.0.0.1:4567/" + new string('A', 64);
        public int Opens, Submissions, Cancellations;
        public CompanionAddress? LastAddress;
        public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Queue<AppFrame> replies = new();
        public Task<ICompanionChannel> OpenAsync(CompanionAddress address, CancellationToken token)
        {
            LastAddress = address;
            Opens++;
            return Task.FromResult<ICompanionChannel>(this);
        }
        public Task SendAsync(Guid session, string action, Guid? task, string? value, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            AppFrame Frame(string kind, int seq = 0) => new(1, session, kind, "Synthetic companion", fault.StartsWith("cancel") ? CompanionInfo.CancelScope : CompanionInfo.Scope, task, seq);
            switch (action)
            {
                case "test":
                    replies.Enqueue(fault switch
                    {
                        "version" => Frame("challenge") with { Version = 2 },
                        "redirect" => Frame("redirect"),
                        "scope" => Frame("challenge") with { Scope = "files" },
                        _ => Frame("challenge")
                    });
                    break;
                case "pair": replies.Enqueue(Frame(value == (remote ? RemoteSecret : "12345678") ? "paired" : "denied")); break;
                case "check": replies.Enqueue(fault == "identity" ? Frame("ready") with { Name = "Someone else" } : Frame("ready")); break;
                case "cancel":
                    Cancellations++;
                    if (fault == "cancelLost") throw new IOException();
                    break;
                case "submit":
                    Submissions++;
                    if (fault == "lost") throw new IOException();
                    replies.Enqueue(Frame("accepted", 1));
                    var done = Frame("completed", 2) with { Result = "safe", Percent = 100 };
                    replies.Enqueue(fault switch
                    {
                        "task" => done with { TaskId = Guid.NewGuid() },
                        "session" => done with { Session = Guid.NewGuid() },
                        "sequence" => done with { Sequence = 1 },
                        "cancelConfirm" or "cancelUnexpected" => Frame("cancelled", 2),
                        "size" => done with { Result = new string('x', 32001) },
                        _ => done
                    });
                    break;
            }
            return Task.CompletedTask;
        }

        public async Task<AppFrame> ReceiveAsync(CancellationToken token)
        {
            if (fault == "preflight" && replies.Peek().Kind == "ready") await Release.Task;
            if ((fault == "delay" || fault.StartsWith("cancel") && fault != "cancelUnexpected") &&
                replies.Peek().Kind is "completed" or "cancelled") await Release.Task;
            return replies.Dequeue();
        }
        public void Dispose() { }
    }

    [Theory]
    [InlineData("version")]
    [InlineData("scope")]
    [InlineData("redirect")]
    public async Task CompanionRejectsIncompatiblePeers(string fault)
    {
        var peer = new Peer(fault);
        var gateway = Linked(peer).Companion;
        Assert.False(await gateway.TestAsync(peer.Address));
        Assert.Null(gateway.Candidate);
        Assert.Equal(0, peer.Submissions);
    }

    [Theory]
    [InlineData("identity")]
    [InlineData("task")]
    [InlineData("session")]
    [InlineData("sequence")]
    [InlineData("size")]
    [InlineData("lost")]
    [InlineData("cancelUnexpected")]
    public async Task CompanionDoesNotReplayUncertainTasks(string fault)
    {
        var peer = new Peer(fault);
        var engine = Linked(peer);
        var gateway = engine.Companion;
        Assert.True(await gateway.TestAsync(peer.Address));
        Assert.True(await gateway.PairAsync(gateway.Candidate!.Session, "12345678"));
        var review = gateway.Prepare("private text")!;
        var reply = await gateway.SendAsync(review, review.Text, true);
        Assert.Null(gateway.Paired);
        Assert.Equal(Failure.Stale, (await gateway.SendAsync(review, review.Text, true)).Failure);
        new SqlitePreferences(root).Open();
        var restarted = Linked(peer);
        Assert.Null(restarted.Companion.Paired);
        if (fault == "identity")
        {
            Assert.Empty(restarted.History());
            Assert.Equal(0, peer.Submissions);
        }
        else
        {
            Assert.Equal(Failure.Uncertain, reply.Failure);
            var row = Assert.Single(restarted.History());
            Assert.Contains("Outcome unknown", row.Status);
            Assert.False(row.CanRepeat || row.CanCancel || row.HasResult);
            Assert.Equal(1, peer.Submissions);
        }
        Assert.Equal(1, peer.Opens);
    }

    [Theory]
    [InlineData("cancelConfirm", Failure.Cancelled)]
    [InlineData("cancelRace", Failure.None)]
    [InlineData("cancelLost", Failure.Uncertain)]
    public async Task CompanionCancellationNeedsTaskAndConfirmation(string scenario, Failure expected)
    {
        var peer = new Peer(scenario);
        var engine = Linked(peer);
        var gateway = engine.Companion;
        Assert.True(await gateway.TestAsync(peer.Address));
        Assert.True(await gateway.PairAsync(gateway.Candidate!.Session, "12345678"));
        var review = gateway.Prepare("one")!;
        var work = gateway.SendAsync(review, "one", true);
        var row = Assert.Single(engine.History());
        Assert.True(row.CanCancel);
        Assert.False(await gateway.CancelAsync(Guid.NewGuid()));
        Assert.Equal(expected != Failure.Uncertain, await gateway.CancelAsync(row.Id));
        Assert.False(await gateway.CancelAsync(row.Id));
        Assert.False(Assert.Single(engine.History()).CanCancel);
        peer.Release.SetResult();
        Assert.Equal(expected, (await work).Failure);
        Assert.Equal(expected == Failure.None, Assert.Single(engine.History()).HasResult);
        Assert.Equal(1, peer.Cancellations);
    }

    [Fact]
    public async Task CompanionLimitsAuthorityToOneVerifiedSessionAndReview()
    {
        var clock = new ManualClock();
        var peer = new Peer();
        var engine = Linked(peer, clock);
        var gateway = engine.Companion;
        foreach (var input in new[] { "http://127.0.0.1:8000", peer.Address + "?next", peer.Address.Replace("127.0.0.1", "localhost"),
            peer.Address.Replace("4567", "80"), peer.Address.Replace("127.0.0.1", "192.0.2.1"), peer.Address.Replace("127.0.0.1", "user@127.0.0.1") })
            Assert.False(await gateway.TestAsync(input));
        Assert.Equal(0, peer.Opens);
        Assert.True(await gateway.TestAsync(peer.Address));
        var old = gateway.Candidate!.Session;
        clock.Expire();
        Assert.False(await gateway.PairAsync(old, "12345678"));
        Assert.True(await gateway.TestAsync(peer.Address));
        Assert.False(await gateway.PairAsync(old, "12345678"));
        Assert.False(await gateway.PairAsync(gateway.Candidate!.Session, "00000000"));
        Assert.True(await gateway.TestAsync(peer.Address));
        Assert.True(await gateway.PairAsync(gateway.Candidate!.Session, "12345678"));
        Assert.Null(gateway.Prepare(new string('a', 4001)));
        var first = gateway.Prepare("one")!;
        Assert.Equal(Failure.Stale, (await gateway.SendAsync(first, "two", true)).Failure);
        Assert.Equal(Failure.Stale, (await gateway.SendAsync(gateway.Prepare("one")!, "one", false)).Failure);
        var expired = gateway.Prepare("three")!;
        clock.Expire();
        Assert.Equal(Failure.Stale, (await gateway.SendAsync(expired, "three", true)).Failure);
        var valid = gateway.Prepare("ok")!;
        Assert.Equal(Failure.None, (await gateway.SendAsync(valid, "ok", true)).Failure);
        Assert.Equal(Failure.Stale, (await gateway.SendAsync(valid, "ok", true)).Failure);
        var pending = gateway.Prepare("do not send")!;
        engine.Models.SetLocalOnly(true);
        Assert.Null(gateway.Paired);
        Assert.False(await gateway.TestAsync(peer.Address));
        Assert.Equal(Failure.Stale, (await gateway.SendAsync(pending, pending.Text, true)).Failure);
        Assert.Equal(1, peer.Submissions);
        Assert.Equal(3, peer.Opens);
        Assert.Equal(0, cloud.Submissions);
    }

    [Theory]
    [InlineData("disconnect")]
    [InlineData("suspend")]
    [InlineData("privacy")]
    public async Task CompanionIgnoresLateCompletionAndRejectsConcurrentReplay(string revoke)
    {
        var peer = new Peer("delay");
        var engine = Linked(peer);
        var gateway = engine.Companion;
        Assert.True(await gateway.TestAsync(peer.Address));
        Assert.True(await gateway.PairAsync(gateway.Candidate!.Session, "12345678"));
        var review = gateway.Prepare("one")!;
        var running = gateway.SendAsync(review, review.Text, true);
        Assert.Equal(Stage.Running, Assert.Single(engine.History()).Stage);
        Assert.Null(gateway.Prepare("more"));
        Assert.Equal(Failure.Stale, (await gateway.SendAsync(review, review.Text, true)).Failure);
        if (revoke == "privacy") engine.Models.SetLocalOnly(true);
        else if (revoke == "suspend") engine.Tasks.Suspend();
        else gateway.Disconnect();
        peer.Release.SetResult();
        Assert.Equal(Failure.Uncertain, (await running).Failure);
        Assert.Null(gateway.Paired);
        Assert.False(Assert.Single(engine.History()).HasResult);
        Assert.Equal(1, peer.Submissions);
    }

    [Fact]
    public async Task CompanionRespectsSingleWorkerAndNativeAdmission()
    {
        var peer = new Peer("delay");
        var engine = Linked(peer);
        var gateway = engine.Companion;
        Assert.Equal(Failure.None, await engine.Models.ConnectAsync(Model, "synthetic", false, default));
        Assert.True(await gateway.TestAsync(peer.Address));
        Assert.True(await gateway.PairAsync(gateway.Candidate!.Session, "12345678"));
        var review = gateway.Prepare("one")!;
        var running = gateway.SendAsync(review, review.Text, true);
        var native = engine.Tasks.SubmitAsync(engine.Tasks.Prepare("native")!, "native", true);
        Assert.Equal(0, cloud.Submissions);
        Assert.Contains(engine.History(), x => x.Stage == Stage.Queued);
        peer.Release.SetResult();
        Assert.Equal(Failure.None, (await running).Failure);
        var call = await cloud.Next();
        Assert.Equal(Failure.QueueFull, (await gateway.SendAsync(gateway.Prepare("two")!, "two", true)).Failure);
        call.Finish();
        Assert.Equal(Failure.None, (await native).Failure);
        Assert.Equal(1, peer.Submissions);
        Assert.True(await engine.Tasks.StopAsync(Wait));
        Assert.Null(gateway.Paired);
    }

    private static async Task Serve(WordCounter app, Action<string> code)
    {
        try { await app.RunAsync(code); }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or System.Security.Authentication.AuthenticationException) { }
    }

    [Fact]
    public async Task CompanionRejectsWrongCertificateBeforePairing()
    {
        using var app = new WordCounter();
        var server = Serve(app, _ => { });
        var gateway = Linked(new CompanionClient()).Companion;
        var bad = app.Address[..^1] + (app.Address[^1] == '0' ? '1' : '0');
        Assert.False(await gateway.TestAsync(bad));
        Assert.Null(gateway.Candidate);
        await server.WaitAsync(Wait);
        Assert.Equal(0, app.Submissions);
    }

    [Fact]
    public Task CompanionDesktopJourney() => TrayJourneyTests.OnDispatcher(async () =>
    {
        using var app = new WordCounter();
        var code = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var server = Task.Run(() => Serve(app, pin => code.TrySetResult(pin)));
        var engine = Linked(new CompanionClient());
        var appearance = new Appearance(new SqlitePreferences(root));
        var vm = new WritingViewModel(engine);
        await vm.InitializeAsync();
        vm.Draft = "Native draft must stay private";
        var shell = new ShellViewModel(appearance, await appearance.LoadAsync(), vm);
        var window = new MainWindow(shell) { Height = 830 };
        static void Click(Button button)
        {
            Assert.True(button.IsVisible && button.IsEnabled, button.Name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        async Task Capture(string name)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var tabs = window.Tabs;
            var scroll = Visuals<ScrollViewer>(tabs).First(v => v.Name == "Page");
            window.UpdateLayout();
            Assert.True(scroll.ExtentWidth <= scroll.ViewportWidth + 1);
            var image = new RenderTargetBitmap((int)tabs.ActualWidth, (int)tabs.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(tabs);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            var dir = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "E3"));
            using var file = File.Create(Path.Combine(dir.FullName, name + ".png"));
            encoder.Save(file);
        }
        try
        {
            window.Show();
            window.MyAgents.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Click(window.ConnectAppLink);
            await Capture("Connect");
            window.PairAddress.Text = app.Address;
            Click(window.TestCompanion);
            await TrayJourneyTests.Until(() => !vm.AppBusy);
            if (!vm.Pairing && server.IsFaulted) await server;
            Assert.True(vm.Pairing, vm.AppMessage);
            await Capture("Pair");
            window.PairCode.Password = await code.Task.WaitAsync(Wait);
            Click(window.ConfirmApp);
            await TrayJourneyTests.Until(() => !vm.AppBusy && vm.AppPaired);
            Assert.Empty(window.PairCode.Password);
            Assert.Single(vm.Managed(), r => r.Connected);
            Assert.Single(vm.Search("Local word"), m => m.ConnectedKey != null);
            Assert.Equal(3, vm.Choices.Count);
            Assert.Equal("Native draft must stay private", vm.Draft);
            window.AppText.Text = "one two three";
            Click(window.AppReviewButton);
            Assert.False(window.AppSend.IsEnabled);
            await Capture("Review");
            shell.ChangeTheme.Execute(null);
            await TrayJourneyTests.Until(() => !shell.Busy);
            window.Width = 700;
            await Capture("Compact");
            window.ApplyTheme(true);
            await Capture("Contrast");
            window.ApplyTheme(false);
            window.AppApproval.IsChecked = true;
            Click(window.AppSend);
            await TrayJourneyTests.Until(() => vm.AppPercent == 50 || !vm.AppBusy);
            Assert.Equal(50, vm.AppPercent);
            Assert.False(window.AppCancel.IsEnabled);
            await Capture("Progress");
            await TrayJourneyTests.Until(() => !vm.AppBusy && vm.HasAppResult);
            await Capture("Result");
            var row = Assert.Single(vm.History);
            Assert.True(row.Connected);
            Assert.NotEqual(row.Id, row.ExternalId);
            Assert.Equal("Words counted · 3", engine.ReadResult(row.Id));
            Assert.Equal(1, app.Submissions);
            Assert.Equal(0, cloud.Submissions);
            Assert.Equal(0, Totals.Calls);
            Click(Visuals<Button>(window.CompanionPanel).Single(b => b.Content as string == "← My Agents"));
            window.AgentKind.SelectedIndex = 3;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Single(window.Cards.Items.Cast<object>());
            Click(Visuals<Button>(window.Cards).Single(b => b.Tag as string == "Profile"));
            await Capture("Profile");
            Assert.False(window.ChatLink.IsVisible);
            Click(Visuals<Button>(window.ProfilePanel).Single(b => b.Content as string == "Open connection"));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Click(window.DisconnectCompanionButton);
            await server.WaitAsync(Wait);
            Assert.Null(engine.Registry.Resolve(row.InstanceKey, null));
            Assert.Equal("Words counted · 3", Linked(new CompanionClient()).ReadResult(row.Id));
        }
        finally { engine.Companion.Disconnect(); window.EndSession(); window.Close(); await vm.Reload(); }
    });
}
