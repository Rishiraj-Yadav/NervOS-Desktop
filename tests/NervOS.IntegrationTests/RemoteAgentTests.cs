using System.IO;
using System.Net;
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
    private static readonly string RemoteSecret = new('B', 64);
    private static readonly string RemoteAddress = "nervos+tls://11.22.33.44:443/" + new string('A', 64);

    [Fact]
    public async Task RemoteRequiresExplicitApprovalAndPublicAddress()
    {
        var peer = new Peer(remote: true);
        var engine = Linked(peer);
        var gateway = engine.Companion;
        foreach (var host in new[] { "127.0.0.1", "0.0.0.0", "localhost", "001.2.3.4", "10.0.0.4", "172.31.0.1",
            "192.168.5.3", "100.64.1.1", "169.254.169.254", "192.0.2.1", "224.1.2.3", "198.18.0.1",
            "256.22.33.44", "11.22..44", "11.22.33", "11.22.33.44.", "11.22.33.+4", "11.22.33.04",
            "user@11.22.33.44", "[::1]", "11.22.33.44:80", "11.22.33.44/path", "11.22.33.44?next" })
            Assert.False(await gateway.TestRemoteAsync(RemoteAddress.Replace("11.22.33.44", host), true));
        Assert.False(await gateway.TestAsync(RemoteAddress));
        Assert.False(await gateway.TestRemoteAsync(peer.Address, true));
        Assert.False(await gateway.TestRemoteAsync(RemoteAddress, false));
        Assert.False(await gateway.TestRemoteAsync(RemoteAddress + "#other", true));
        Assert.False(await gateway.TestRemoteAsync(RemoteAddress.Replace(":443/", ":8443/"), true));
        Assert.Null(CompanionAddress.Parse(RemoteAddress));
        engine.Models.SetLocalOnly(true);
        Assert.False(await gateway.TestRemoteAsync(RemoteAddress, true));
        Assert.Equal(0, peer.Opens);
        Assert.Equal(0, peer.Submissions);
    }

    [Fact]
    public async Task RemoteExpiresEvenWithFreshReviewAndRejectsReplacedEndpoint()
    {
        var peer = new Peer(remote: true);
        var clock = new ManualClock();
        var engine = Linked(peer, clock);
        var gateway = engine.Companion;
        Assert.True(await gateway.TestRemoteAsync(RemoteAddress, true));
        var challenge = gateway.Candidate!.Session;
        clock.Expire();
        Assert.False(await gateway.PairAsync(challenge, RemoteSecret));
        foreach (var code in new[] { "12345678", new string('A', 64), new string('C', 64) })
        {
            Assert.True(await gateway.TestRemoteAsync(RemoteAddress, true));
            Assert.False(await gateway.PairAsync(gateway.Candidate!.Session, code));
        }
        Assert.True(await gateway.TestRemoteAsync(RemoteAddress, true));
        Assert.True(await gateway.PairAsync(gateway.Candidate!.Session, RemoteSecret));
        var change = RemoteAddress.Replace("11.22.33.44", "11.22.33.45");
        Assert.False(await gateway.TestRemoteAsync(change, true));
        Assert.Equal("11.22.33.44", peer.LastAddress!.RemoteHost);
        var prior = gateway.Paired!.Address.Key;
        Assert.NotEqual(CompanionAddress.Parse(peer.Address)!.Key, prior);
        clock.Now += 599 * clock.TimestampFrequency;
        var review = gateway.Prepare("private")!;
        clock.Now += clock.TimestampFrequency;
        Assert.Equal(Failure.Stale, (await gateway.SendAsync(review, review.Text, true)).Failure);
        Assert.Null(gateway.Paired);
        Assert.True(await gateway.TestRemoteAsync(change, true));
        Assert.True(await gateway.PairAsync(gateway.Candidate!.Session, RemoteSecret));
        Assert.NotEqual(prior, gateway.Paired!.Address.Key);
        Assert.Equal(Failure.Stale, (await gateway.SendAsync(review, review.Text, true)).Failure);
        Assert.Equal(0, peer.Submissions);
        Assert.Empty(engine.History());
        gateway.Disconnect();
    }

    [Fact]
    public async Task RemotePrivacyRevokesPreflightBeforeAnySubmission()
    {
        var peer = new Peer("preflight", true);
        var engine = Linked(peer);
        var gateway = engine.Companion;
        Assert.True(await gateway.TestRemoteAsync(RemoteAddress, true));
        Assert.True(await gateway.PairAsync(gateway.Candidate!.Session, RemoteSecret));
        var review = gateway.Prepare("private")!;
        var operation = gateway.SendAsync(review, review.Text, true);
        Assert.False(operation.IsCompleted);
        engine.Models.SetLocalOnly(true);
        peer.Release.SetResult();
        Assert.Equal(Failure.Unavailable, (await operation.WaitAsync(Wait)).Failure);
        Assert.Empty(engine.History());
        Assert.Null(gateway.Paired);
        Assert.Equal(0, peer.Submissions);
    }

    [Fact]
    public async Task RemoteCancellationRequiresConfirmation()
    {
        var peer = new Peer("cancelConfirm", true);
        var engine = Linked(peer);
        var gateway = engine.Companion;
        Assert.True(await gateway.TestRemoteAsync(RemoteAddress, true));
        Assert.True(await gateway.PairAsync(gateway.Candidate!.Session, RemoteSecret));
        var review = gateway.Prepare("private")!;
        var operation = gateway.SendAsync(review, review.Text, true);
        var id = Assert.Single(engine.History()).Id;
        Assert.True(await gateway.CancelAsync(id));
        Assert.False(operation.IsCompleted);
        Assert.False(await gateway.CancelAsync(id));
        peer.Release.SetResult();
        Assert.Equal(Failure.Cancelled, (await operation.WaitAsync(Wait)).Failure);
        Assert.Equal(1, peer.Cancellations);
        gateway.Disconnect();
    }

    [Theory]
    [InlineData("privacy")]
    [InlineData("expiry")]
    [InlineData("disconnect")]
    [InlineData("suspend")]
    public async Task RemoteLateCompletionCannotRestoreAccess(string reason)
    {
        var clock = new ManualClock();
        var peer = new Peer("delay", true);
        var engine = Linked(peer, clock);
        var gateway = engine.Companion;
        Assert.True(await gateway.TestRemoteAsync(RemoteAddress, true));
        Assert.True(await gateway.PairAsync(gateway.Candidate!.Session, RemoteSecret));
        var review = gateway.Prepare("private")!;
        var operation = gateway.SendAsync(review, review.Text, true);
        Assert.Equal(1, peer.Submissions);
        if (reason == "privacy") engine.Models.SetLocalOnly(true);
        else if (reason == "expiry") clock.Now += 601 * clock.TimestampFrequency;
        else if (reason == "suspend") engine.Tasks.Suspend();
        else gateway.Disconnect();
        peer.Release.SetResult();
        Assert.Equal(Failure.Uncertain, (await operation.WaitAsync(Wait)).Failure);
        Assert.Equal(Failure.Stale, (await gateway.SendAsync(review, review.Text, true)).Failure);
        var row = Assert.Single(engine.History());
        Assert.False(row.HasResult || row.CanRepeat);
        Assert.DoesNotContain("11.22", row.InstanceKey);
        Assert.DoesNotContain(RemoteSecret, row.ToString());
        Assert.Contains("Outcome unknown", row.Status);
        Assert.Null(gateway.Paired);
        Assert.Equal(1, peer.Submissions);
        Assert.Equal(0, cloud.Submissions);
    }

    [Theory]
    [InlineData("identity", 0)]
    [InlineData("lost", 1)]
    [InlineData("session", 1)]
    public async Task RemoteRejectsIdentityChangesAndDoesNotFallback(string fault, int sent)
    {
        var peer = new Peer(fault, true);
        var gateway = Linked(peer).Companion;
        Assert.True(await gateway.TestRemoteAsync(RemoteAddress, true));
        Assert.True(await gateway.PairAsync(gateway.Candidate!.Session, RemoteSecret));
        Assert.Equal(Failure.Stale, (await gateway.SendAsync(gateway.Prepare("a")!, "a", false)).Failure);
        var review = gateway.Prepare("one")!;
        Assert.Equal(sent == 0 ? Failure.Unavailable : Failure.Uncertain,
            (await gateway.SendAsync(review, review.Text, true)).Failure);
        Assert.Null(gateway.Paired);
        Assert.Equal(sent, peer.Submissions);
        Assert.Equal(1, peer.Opens);
        Assert.Equal(0, cloud.Submissions);
    }

    // Exercise the actual TLS and frame implementation, substituting only a loopback socket.
    private static CompanionClient RemoteTransport(WordCounter app) => new(endpoint =>
    {
        if (endpoint.ToString() != "11.22.33.44:443") throw new InvalidDataException();
        return new(IPAddress.Loopback, CompanionAddress.Parse(app.Address)!.Port);
    });

    [Fact]
    public async Task RemoteWrongPinRefusedBeforePairing()
    {
        using var app = new WordCounter(remote: true);
        var server = Serve(app, _ => { });
        var gateway = Linked(RemoteTransport(app)).Companion;
        Assert.False(await gateway.TestRemoteAsync(RemoteAddress, true));
        Assert.Null(gateway.Candidate);
        await server.WaitAsync(Wait);
        Assert.Equal(0, app.Submissions);
    }

    [Fact]
    public Task RemoteDesktopJourney() => TrayJourneyTests.OnDispatcher(async () =>
    {
        using var app = new WordCounter(remote: true);
        var code = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var server = Task.Run(() => Serve(app, pin => code.TrySetResult(pin)));
        var engine = Linked(RemoteTransport(app));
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
            var dir = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "E9"));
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
            window.RemoteSwitch.IsChecked = true;
            Assert.False(window.FindLocalApps.IsVisible);
            window.NetworkApproval.IsChecked = true;
            window.PairAddress.Text = "nervos+tls://11.22.33.44:443/" + CompanionAddress.Parse(app.Address)!.Fingerprint;
            Assert.False(vm.NetworkConsent);
            Click(window.TestCompanion);
            Assert.False(vm.Pairing);
            window.NetworkApproval.IsChecked = true;
            await Capture("Remote");
            Click(window.TestCompanion);
            await TrayJourneyTests.Until(() => !vm.AppBusy);
            if (!vm.Pairing && server.IsFaulted) await server;
            Assert.True(vm.Pairing, vm.AppMessage);
            await Capture("Pair");
            window.PairCode.Password = await code.Task.WaitAsync(Wait);
            Click(window.ConfirmApp);
            await TrayJourneyTests.Until(() => !vm.AppBusy && vm.AppPaired);
            Assert.Empty(window.PairCode.Password);
            Assert.True(Assert.Single(vm.Managed(), r => r.Connected).Remote);
            Assert.Contains("11.22.33.44:443", vm.AppIdentity);
            Assert.Contains("leaves this PC", vm.AppWarning);
            Assert.False(vm.NetworkConsent);
            Assert.Single(vm.Search("Workshop"), m => m.ConnectedKey != null);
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
            Assert.StartsWith("connected:remote:", row.InstanceKey);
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
            Assert.Equal("Words counted · 3", Linked(RemoteTransport(app)).ReadResult(row.Id));
        }
        finally { engine.Companion.Disconnect(); window.EndSession(); window.Close(); await vm.Reload(); }
    });
}
