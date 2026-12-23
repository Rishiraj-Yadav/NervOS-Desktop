using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Application.Settings;
using NervOS.Core.Agents;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure.Documents;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Security;
using Xunit;
using static NervOS.Core.Agents.ToolRegistry;
using static NervOS.IntegrationTests.CandidateAccessibilityTests;

namespace NervOS.IntegrationTests;

[Collection("Windows lifecycle")]
public sealed class ToolTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("NervOS-tools-").FullName;
    private readonly ControlledCloud cloud = new();
    private readonly AgentEngine engine;
    private IToolManager Tools => engine.Tools;
    private static readonly ToolAgent Writer = new(Template.Writing);

    public ToolTests()
    {
        new SqlitePreferences(root).Open();
        engine = Create(new LocalDocuments(root));
    }

    private AgentEngine Create(IDocuments documents)
    {
        var instance = new AgentEngine(new WritingStore(root), new WindowsCredentials(root), cloud, documents: documents);
        Assert.Equal(Failure.None, instance.Restore());
        return instance;
    }

    public void Dispose()
    {
        Directory.Delete(root, true);
        Assert.Equal(0, cloud.Checks + cloud.Submissions);
    }

    [Fact]
    public void UnknownToolsAndInvalidSubjectsNeverAcquirePermissions()
    {
        Assert.Equal(All.Count, All.Select(t => t.Id).Distinct().Count());
        foreach (var id in new[] { "system.execute", "files.delete", "TEXT.STATISTICS", "", "files.list" })
        {
            Assert.False(Tools.SetPermission(Writer, id, ToolPermission.Allowed));
            Assert.Equal(ToolOutcome.Blocked, Tools.Request(Writer, id, "synthetic").Outcome);
        }
        Assert.False(Tools.SetPermission(Writer, Extract, ToolPermission.Allowed));
        Assert.False(Tools.SetPermission(Writer, Statistics, (ToolPermission)99));
        Assert.Equal(ToolPermission.Denied, Tools.Permission(new((Template)99), Statistics));
        Assert.Equal(ToolPermission.Denied, Tools.Permission(new(Template.Writing, Guid.NewGuid()), Statistics));
        Assert.Equal(ToolOutcome.Blocked, Tools.Request(Writer, Statistics, new string('a', Review.MaxCharacters + 1)).Outcome);
        Assert.Null(Tools.Pending);
    }

    [Fact]
    public async Task OneImmutableRequestSurvivesFileReplacementAndOnlyOneDecisionWins()
    {
        var path = Path.Combine(root, "fixture.txt");
        File.WriteAllText(path, "original synthetic input");
        Assert.Equal(ToolOutcome.Pending, Tools.Request(Writer, Extract, path).Outcome);
        var approval = Tools.Pending!;
        Assert.Equal("original synthetic input", approval.Preview);
        Assert.DoesNotContain(root, approval.Scope);
        File.WriteAllText(path, "changed");
        Assert.Equal(ToolOutcome.Busy, Tools.Request(Writer, Extract, path).Outcome);
        Assert.Equal(ToolOutcome.Stale, Tools.Decide(Guid.NewGuid(), true).Outcome);
        var results = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(() => Tools.Decide(approval.Id, true))));
        Assert.Equal(approval.Preview, Assert.Single(results, r => r.Outcome == ToolOutcome.Completed).Output);
        Assert.Equal(15, results.Count(r => r.Outcome == ToolOutcome.Stale && r.Output == null));
        var decision = Assert.Single(Tools.Decisions);
        Assert.DoesNotContain("fixture", decision.ToString());
        Assert.DoesNotContain("synthetic", decision.ToString());
        Assert.Empty(engine.History());
        Assert.Null(Tools.Pending);
    }

    [Fact]
    public void PolicyIsScopedAndRevocationCannotBeUndoneByRegranting()
    {
        Assert.Equal(ToolOutcome.Pending, Tools.Request(Writer, Statistics, "sample").Outcome);
        var id = Tools.Pending!.Id;
        Assert.True(Tools.SetPermission(Writer, Statistics, ToolPermission.Denied));
        Assert.Equal(ToolOutcome.Revoked, Assert.Single(Tools.Decisions).Outcome);
        Assert.Equal(ToolOutcome.Blocked, Tools.Request(Writer, Statistics, "sample").Outcome);
        Assert.True(Tools.SetPermission(Writer, Statistics, ToolPermission.Allowed));
        Assert.Equal(ToolOutcome.Stale, Tools.Decide(id, true).Outcome);
        Assert.Equal(ToolPermission.Ask, Tools.Permission(new(Template.Study), Statistics));
        Assert.Equal(ToolPermission.Ask, Tools.Permission(Writer, Metadata));
        Assert.Equal(ToolPermission.Ask, Create(new LocalDocuments(root)).Tools.Permission(Writer, Statistics));
        for (int i = 0; i < 25; i++)
            Assert.Equal("3 words · 6 characters · 2 lines", Tools.Request(Writer, Statistics, "a b\r\nc").Output);
        Assert.Equal(20, Tools.Decisions.Count);
    }

    [Fact]
    public void ProfileEditsDisableAndRemovalRevokeAccess()
    {
        var model = Destination.Supported[0];
        var agent = engine.Agents.SaveProfile(null, "Fixture", "", "Read", model);
        ToolAgent Key() => new(Template.Writing, agent.Id, agent.Version);
        var old = Key();
        Assert.Equal(ToolOutcome.Blocked, Tools.Request(old, Metadata, "invalid").Outcome);
        Assert.False(Tools.SetPermission(old, Extract, ToolPermission.Ask));
        Assert.True(Tools.SetPermission(old, Statistics, ToolPermission.Allowed));
        agent = engine.Agents.SaveProfile(agent, agent.Name, "", "Edited", model, true);
        Assert.Equal(ToolPermission.Denied, Tools.Permission(old, Statistics));
        Assert.Equal(ToolPermission.Ask, Tools.Permission(Key(), Statistics));
        var path = Path.Combine(root, "fixture.txt");
        File.WriteAllBytes(path, [0, 255]);
        Assert.Equal(ToolOutcome.Pending, Tools.Request(Key(), Metadata, path).Outcome);
        Assert.Empty(Tools.Pending!.Preview);
        Assert.Contains("2 bytes", Tools.Decide(Tools.Pending.Id, true).Output);
        Assert.Throws<DocumentException>(() => Tools.Request(Key(), Extract, path));
        Assert.Throws<DocumentException>(() => Tools.Request(Key(), Metadata, Path.Combine(root, "..", "outside.txt")));
        Tools.Request(Key(), Metadata, path);
        var id = Tools.Pending!.Id;
        agent = engine.Agents.SaveProfile(agent, agent.Name, "", "Updated", model);
        Assert.Equal(ToolOutcome.Stale, Tools.Decide(id, true).Outcome);
        Tools.Request(Key(), Statistics, "sample");
        engine.Agents.SetEnabled(agent, false);
        Assert.Null(Tools.Pending);
        agent = Assert.Single(engine.Agents.Profiles);
        Assert.Equal(ToolOutcome.Blocked, Tools.Request(Key(), Statistics, "sample").Outcome);
        engine.Agents.SetEnabled(agent, true);
        agent = Assert.Single(engine.Agents.Profiles);
        Tools.Request(Key(), Statistics, "sample");
        engine.Agents.Remove(agent);
        Assert.Null(Tools.Pending);
    }

    private sealed class DelayedImport : IDocuments
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public DocumentInput Read(string path)
        {
            Started.SetResult();
            Continue.Task.WaitAsync(TimeSpan.FromSeconds(8)).GetAwaiter().GetResult();
            return new("sample.txt", 4, "text");
        }
        public DocumentInput Metadata(string path) => throw new InvalidOperationException();
        public ExportState Export(string path, string output, bool confirmed, bool requireNew) => throw new InvalidOperationException();
    }

    [Fact]
    public async Task SleepAndStopInvalidatePendingAndInFlightImports()
    {
        var adapter = new DelayedImport();
        var instance = Create(adapter);
        var tools = instance.Tools;
        tools.SetPermission(Writer, Statistics, ToolPermission.Allowed);
        var request = Task.Run(() => tools.Request(Writer, Extract, "fixture"));
        await adapter.Started.Task.WaitAsync(TimeSpan.FromSeconds(8));
        instance.Tasks.Suspend();
        adapter.Continue.SetResult();
        Assert.Equal(ToolOutcome.Stale, (await request).Outcome);
        Assert.Equal(ToolPermission.Ask, tools.Permission(Writer, Statistics));
        tools.Request(Writer, Statistics, "synthetic");
        var id = tools.Pending!.Id;
        instance.Tasks.Suspend();
        Assert.Equal(ToolOutcome.Stale, tools.Decide(id, true).Outcome);
        tools.Request(Writer, Statistics, "synthetic");
        Assert.True(await instance.Tasks.StopAsync(TimeSpan.FromSeconds(5)));
        Assert.Null(tools.Pending);
        Assert.Equal(ToolOutcome.Blocked, tools.Request(Writer, Statistics, "synthetic").Outcome);
    }

    [Fact]
    public Task DesktopRequestsDeniesApprovesAndClearsLocalOutput() => TrayJourneyTests.OnDispatcher(async () =>
    {
        var appearance = new Appearance(new SqlitePreferences(root));
        var theme = await appearance.LoadAsync();
        var vm = new WritingViewModel(engine);
        await vm.InitializeAsync();
        vm.Draft = "untouched";
        var shell = new ShellViewModel(appearance, theme, vm);
        var window = new MainWindow(shell) { Height = 840 };
        static void Click(Button button)
        {
            Assert.True(button.IsEnabled && button.IsVisible);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        async Task Capture(string name)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
            var tabs = window.Tabs;
            var image = new RenderTargetBitmap((int)tabs.ActualWidth, (int)tabs.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(tabs);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Phase13"));
            using var file = File.Create(Path.Combine(folder.FullName, name + ".png"));
            encoder.Save(file);
        }
        try
        {
            window.Show();
            window.MyAgents.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Click(Visuals<Button>(window.Cards).First(b => AutomationProperties.GetName(b) == AgentProfile.BuiltIn && b.Content is DockPanel));
            Click(Visuals<Button>(window.ProfilePanel).Single(b => b.Content as string == "Tools and permissions"));
            window.ToolPicker.SelectedIndex = 2;
            Assert.Equal(Extract, vm.SelectedTool.Id);
            Assert.DoesNotContain(Visuals<Button>(window.ToolPanel), b => b.Content as string == "Allow this session");
            window.ToolPicker.SelectedIndex = 1;
            Click(Visuals<Button>(window.ToolPanel).Single(b => b.Content as string == "Deny access"));
            Assert.False(window.RequestToolButton.IsEnabled);
            Click(Visuals<Button>(window.ToolPanel).Single(b => b.Content as string == "Allow this session"));
            Assert.True(window.RequestToolButton.IsEnabled);
            window.ToolPicker.SelectedIndex = 0;
            Assert.Equal("Text statistics", vm.SelectedTool.ToString());
            const string sample = "Bring the workshop notes on Friday.\r\nShare feedback on Monday.";
            window.ToolInput.Text = sample;
            await Capture("Permissions");
            Click(window.RequestToolButton);
            await TrayJourneyTests.Until(() => window.Activity.IsSelected && window.DenyTool.IsVisible);
            var first = vm.PendingTool!;
            Assert.Equal(sample, first.Preview);
            await Capture("Approval");
            Click(window.DenyTool);
            Assert.Empty(vm.ToolOutput);
            Assert.Equal(ToolOutcome.Stale, Tools.Decide(first.Id, true).Outcome);
            window.MyAgents.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            shell.ChangeTheme.Execute(null);
            await TrayJourneyTests.Until(() => !shell.Busy);
            window.Width = 700;
            window.ToolInput.Text = sample;
            await Capture("Narrow");
            Click(window.RequestToolButton);
            await TrayJourneyTests.Until(() => window.Activity.IsSelected && window.ApproveTool.IsVisible);
            Click(window.ApproveTool);
            Assert.Contains("10 words", vm.ToolOutput);
            await Capture("Completed");
            Click(Visuals<Button>(window.ApprovalPanel).Single(b => b.Content as string == "Close"));
            Assert.Empty(vm.ToolOutput);
            Assert.Equal("untouched", vm.Draft);
            Assert.False(vm.Consent);
            Assert.Empty(vm.History);
        }
        finally { window.EndSession(); window.Close(); }
    });
}
