using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NervOS.Application.Engine;
using NervOS.Application.Settings;
using NervOS.Core.Agents;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure.Persistence;
using Xunit;
using static NervOS.IntegrationTests.CandidateAccessibilityTests;

namespace NervOS.IntegrationTests;

public sealed partial class QueueTests
{
    [Fact]
    public async Task AgentLimitsRecheckQueuedWorkAndKeepSeparateCounters()
    {
        await Connect();
        var profile = session.Agents.SaveProfile(null, "Notes", "", "Summarize", Model);
        var first = Submit("one", profile);
        var running = await cloud.Next();
        var waiting = Submit("two", profile);
        profile = session.Agents.SaveProfile(profile, "New name", "", "Summarize", Model, options: new(DailyCalls: 1));
        running.Finish();
        var result = await first;
        Assert.Equal(Failure.CallLimit, (await waiting).Failure);
        session.Delete(result.TaskId!.Value, true, true);
        Assert.Equal(Failure.CallLimit, (await Submit("three", profile)).Failure);
        var other = session.Agents.SaveProfile(null, "Other", "", "Summarize", Model, options: new(DailyCalls: 10));
        var allowed = Submit("four", other);
        (await cloud.Next()).Finish();
        await allowed;
        session.SetLimits(new(DailyCalls: 2));
        Assert.Equal(Failure.CallLimit, (await Submit("five", other)).Failure);
        Assert.Equal(2, cloud.Submissions);
    }

    [Fact]
    public async Task AgentBudgetsRequirePricesAndKnownCostsForThatAgent()
    {
        await Connect();
        var profile = session.Agents.SaveProfile(null, "Notes", "", "Summarize", Model, options: new(MonthlyUsd: 1));
        Assert.Equal(Failure.Budget, (await Submit("missing rates", profile)).Failure);
        session.SetLimits(new(InputRate: 1, OutputRate: 2));
        var other = session.Agents.SaveProfile(null, "Other", "", "Explain", Model, options: new(DailyUsd: .000001m));
        Assert.Equal(Failure.Budget, (await Submit("insufficient", other)).Failure);
        Assert.Equal(0, Totals.Calls);
        var allowed = Submit("unknown cost", profile);
        (await cloud.Next()).Finish();
        await allowed;
        Assert.Equal(Failure.Budget, (await Submit("unknown", profile)).Failure);
        other = session.Agents.SaveProfile(other, "Other", "", "Explain", Model, options: new(DailyUsd: 1));
        var next = Submit("independent", other);
        (await cloud.Next()).Response.SetResult(new(Failure.None, "done", usage: new(100, 100)));
        await next;
        session.SetLimits(new(InputRate: 1, OutputRate: 2, MonthlyUsd: 10));
        Assert.Equal(Failure.Budget, (await Submit("shared unknown", other)).Failure);
        Assert.Equal(2, cloud.Submissions);
    }

    [Fact]
    public async Task AgentTimeoutUsesShorterDeadlineAndRejectsLateOutput()
    {
        await Connect();
        session.SetLimits(new(Seconds: 15));
        var profile = session.Agents.SaveProfile(null, "Quick", "", "Explain", Model, options: new(Seconds: 1));
        var pending = Submit("short", profile);
        var sent = await cloud.Next();
        await TrayJourneyTests.Until(() => sent.Token.IsCancellationRequested);
        sent.Finish();
        Assert.Equal(Failure.Timeout, (await pending).Failure);
        Assert.False(session.History().Single().HasResult);
        Assert.Equal(2, new AgentOptions(Seconds: 10).Deadline(2));
        Assert.Equal(10, new AgentOptions(Seconds: 10).Deadline(0));
    }

    [Fact]
    public async Task AgentSetupSavesOfflineAndDuplicatesOnlyConfiguration()
    {
        var vm = new WritingViewModel(session);
        await vm.InitializeAsync();
        vm.Edit(true, false);
        vm.Name = "Notes";
        vm.EditorTarget = Model;
        vm.UseStarter(Template.Study);
        vm.AllowDocuments = true;
        vm.MetadataEnabled = vm.ExternalEnabled = false;
        vm.DayCap = .5m.ToString();
        vm.MonthCap = "6";
        vm.TimeoutCap = "60";
        vm.CallCap = "-1";
        await vm.SaveAsync();
        Assert.True(vm.EditorOpen && vm.AdvancedOpen);
        Assert.Empty(store.Profiles());
        vm.CallCap = "3";
        await vm.SaveAsync();
        var original = Assert.Single(store.Profiles());
        Assert.Equal(new AgentOptions(ProfileIcon.Book, BlockedTools.FileDetails | BlockedTools.External, 3, 60, .5m, 6), original.Options);
        Assert.Equal("Needs setup", vm.ResolveAgent(original.Id.ToString())!.Readiness);
        var owner = new ToolAgent(Template.Writing, original.Id, original.Version);
        Assert.False(session.Tools.SetPermission(owner, ToolRegistry.Metadata, ToolPermission.Ask));
        Assert.True(session.Tools.SetPermission(owner, ToolRegistry.Statistics, ToolPermission.Allowed));
        Assert.Equal(0, cloud.Submissions);
        await Connect();
        session.SetLimits(new(InputRate: 1, OutputRate: 2));
        var task = Submit("private input", original);
        (await cloud.Next()).Finish();
        await task;
        await vm.Reload();
        vm.Draft = "private draft";
        vm.Edit(false, true);
        await vm.SaveAsync();
        var copy = vm.Current.Agent!;
        Assert.NotEqual(original.Id, copy.Id);
        Assert.Empty(vm.Draft);
        Assert.Equal(original.Options, copy.Options);
        Assert.Equal(ToolPermission.Ask, session.Tools.Permission(new(Template.Writing, copy.Id, copy.Version), ToolRegistry.Statistics));
        var row = vm.ResolveAgent(copy.Id.ToString())!;
        Assert.Empty(row.Tasks);
        Assert.Equal(0, row.Today.Calls);
        Assert.Equal(1, cloud.Submissions);
    }

    [Fact]
    public Task AgentSetupDesktopJourney() => TrayJourneyTests.OnDispatcher(async () =>
    {
        var appearance = new Appearance(new SqlitePreferences(root));
        var vm = new WritingViewModel(session);
        await vm.InitializeAsync();
        await vm.ConnectAsync("synthetic", false);
        var shell = new ShellViewModel(appearance, await appearance.LoadAsync(), vm);
        var window = new MainWindow(shell) { Height = 984 };
        static void Click(Button b)
        {
            Assert.True(b.IsEnabled && b.IsVisible);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        async Task Capture(string name, bool bottom = false)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var tabs = window.Tabs;
            var scroll = Visuals<ScrollViewer>(tabs).First(v => v.Name == "Page");
            if (bottom) scroll.ScrollToEnd();
            else scroll.ScrollToTop();
            window.UpdateLayout();
            Assert.True(scroll.ExtentWidth <= scroll.ViewportWidth + 1);
            var image = new RenderTargetBitmap((int)tabs.ActualWidth, (int)tabs.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(tabs);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            var dir = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "E2"));
            using var file = File.Create(Path.Combine(dir.FullName, name + ".png"));
            encoder.Save(file);
        }
        try
        {
            window.Show();
            window.MyAgents.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Click(Visuals<Button>(window.DirectoryPanel).Single(b => b.Content as string == "+ Create agent"));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Click(window.StudyStarter);
            window.SetupName.Text = "Revision coach";
            Assert.Equal(Model, vm.EditorTarget);
            await Capture("Create");
            window.SetupAdvanced.IsExpanded = true;
            window.SetupDocuments.IsChecked = true;
            window.SetupCallCap.Text = "5";
            window.SetupTimeoutCap.Text = "30";
            await Capture("Advanced", true);
            shell.ChangeTheme.Execute(null);
            await TrayJourneyTests.Until(() => !shell.Busy);
            window.Width = 700;
            window.Height = 680;
            await Capture("Compact", true);
            Click(window.SetupSave);
            await TrayJourneyTests.Until(() => !vm.Busy);
            Assert.False(vm.EditorOpen, vm.EditorMessage);
            Assert.True(vm.Ready);
            Assert.Equal(5, vm.Current.Agent!.Options.DailyCalls);
            Assert.True(vm.Current.Agent.AllowDocuments);
            Assert.Equal(0, cloud.Submissions);
            await Capture("Saved");
            Click(Visuals<Button>(window.TaskPanel).Single(b => b.Content as string == "Edit"));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(Model, window.SetupModel.SelectedItem);
            Assert.Equal("Revision coach", window.SetupName.Text);
            Assert.Equal(ProfileIcon.Book, vm.SelectedIcon);
            Assert.False(vm.ExternalEnabled);
            window.SetupAdvanced.IsExpanded = true;
            Assert.Equal("5", window.SetupCallCap.Text);
            Assert.Equal("30", window.SetupTimeoutCap.Text);
            window.SetupTimeoutCap.Text = "0";
            Click(window.SetupSave);
            Assert.True(vm.EditorOpen);
            Assert.Contains("duration", vm.EditorMessage);
            Assert.Equal(1, store.Profiles().Single().Version);
            window.SetupTimeoutCap.Text = "25";
            Click(window.SetupSave);
            await TrayJourneyTests.Until(() => !vm.Busy);
            Assert.False(vm.EditorOpen, vm.EditorMessage);
            Assert.Equal(25, store.Profiles().Single().Options.Seconds);
            vm.Draft = "Synthetic lecture";
            vm.Prepare();
            vm.Consent = true;
            var sending = vm.SubmitAsync();
            (await cloud.Next()).Finish();
            await sending;
            Assert.Equal(1, cloud.Submissions);
        }
        finally { window.EndSession(); window.Close(); await vm.Reload(); }
    });
}
