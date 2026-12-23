using System.Text;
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
using NervOS.Infrastructure.Documents;
using NervOS.Infrastructure.Persistence;
using Xunit;
using static NervOS.IntegrationTests.CandidateAccessibilityTests;

namespace NervOS.IntegrationTests;

public sealed partial class QueueTests
{
    private static AgentPackage Example() => AgentPackage.Decode(File.ReadAllBytes(Path.Combine(
        AppContext.BaseDirectory, "../../../../../samples/reading-notes.nervos")));

    [Fact]
    public void PackageRejectsUnsafeSchemasWithoutWrites()
    {
        var files = new LocalDocuments(root);
        var path = Path.Combine(root, "bad.nervos");
        var json = Encoding.UTF8.GetString(Example().Encode());
        foreach (var malformed in new[]
        {
            "PK\u0003\u0004../run.exe", "MZ", "[]", "null", json + json,
            json.Replace("\"schema\": 1", "\"schema\": 2"),
            json.Replace("\"schema\": 1", "\"schema\": 1,\"schema\": 1"),
            json.Replace("\"schema\": 1", "\"schema\": 1,\"\\u0073chema\": 1"),
            json.Replace("\"schema\": 1", "\"schema\": 1,\"command\":\"../run.exe\""),
            json.Replace("\"text\"", "\"network\""), json.Replace("files.metadata", "files.organize"),
            json.Replace("files.metadata", "text.statistics"), json.Replace("\"documents\"", "null"),
            json.Replace("\"Reading notes\"", "null"), json.Replace("Reading notes", "Bad\\u202ename"),
            json.Replace("Reading notes", "Bad\\u0000name"), json.Replace("Reading notes", new string('a', 81)),
            json.Replace("\"optional\":", "\"extra\":"), json.Replace("1.0.0", "1.0/.."),
            new string('X', AgentPackage.MaxBytes + 1)
        })
        {
            Assert.NotEqual(json, malformed);
            File.WriteAllText(path, malformed);
            Assert.Throws<PackageException>(() => files.ReadPackage(path));
        }
        File.WriteAllBytes(path, [0xff, 0xfe, 0]);
        Assert.Throws<PackageException>(() => files.ReadPackage(path));
        Assert.Throws<PackageException>(() => files.ReadPackage(Path.Combine(root, "..", "other.nervos")));
        Assert.Throws<PackageException>(() => files.ReadPackage(path + ":stream"));
        Assert.Throws<PackageException>(() => files.ReadPackage(@"\\server\share\agent.nervos"));
        Assert.Empty(store.Profiles());
        Assert.Empty(store.History());
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public async Task PackageLocalOnlyAndStorageFailureDoNotLeavePartialInstalls()
    {
        var sample = Example();
        var vm = new WritingViewModel(session);
        await vm.InitializeAsync();
        await vm.TogglePrivacyAsync();
        AgentProfile Install() => session.Agents.Install(sample, true, sample.Name, "", sample.Instructions, Model,
            false, new(Blocked: AgentPackage.AllTools));
        Assert.Throws<PackageException>(() => Install());
        Assert.Empty(store.Profiles());
        await vm.TogglePrivacyAsync();
        using var db = SqlitePreferences.Connect(Path.Combine(root, "Data", "nervos.db"), Microsoft.Data.Sqlite.SqliteOpenMode.ReadWrite);
        using var command = db.CreateCommand();
        command.CommandText = "CREATE TRIGGER reject_package AFTER INSERT ON Agents BEGIN SELECT RAISE(ABORT, 'synthetic'); END;";
        command.ExecuteNonQuery();
        Assert.Throws<NervOS.Application.Ports.StorageException>(() => Install());
        Assert.Empty(store.Profiles());
        Assert.Empty(session.Agents.Profiles);
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public async Task PackageInstallIsAtomicAndKeepsIndependentAccessUsageAndResults()
    {
        var files = new LocalDocuments(root);
        var package = Example();
        var path = Path.Combine(root, "sample.nervos");
        files.WritePackage(path, package);
        var vm = new WritingViewModel(session, packageFiles: files);
        await vm.InitializeAsync();
        await Connect();
        Assert.True(vm.OpenPackage(path));
        Assert.False(vm.AllowDocuments || vm.ExternalEnabled || vm.StatisticsEnabled);
        Assert.Null(vm.EditorTarget);
        vm.EditorTarget = Model;
        await vm.SaveAsync();
        Assert.True(vm.EditorOpen);
        Assert.Empty(store.Profiles());
        vm.PackageReviewed = true;
        vm.StatisticsEnabled = true;
        vm.Prompt = "Custom instructions";
        Assert.False(vm.PackageReviewed);
        vm.PackageReviewed = true;
        File.WriteAllText(path, "untrusted replacement");
        await vm.SaveAsync();
        var first = Assert.Single(store.Profiles());
        Assert.Equal(package, first.Package);
        Assert.Equal("Custom instructions", first.Instructions);
        Assert.Equal(0, cloud.Submissions);
        File.WriteAllBytes(path, package.Encode());
        Assert.True(vm.OpenPackage(path));
        Assert.Equal("Reading notes (2)", vm.Name);
        vm.EditorTarget = Destination.Supported[1];
        vm.AllowDocuments = true;
        vm.MetadataEnabled = true;
        vm.PackageReviewed = true;
        await vm.SaveAsync();
        var second = vm.Current.Agent!;
        Assert.NotEqual(first.Id, second.Id);
        Assert.NotEqual(first.Target, second.Target);
        Assert.True(second.AllowDocuments);
        Assert.Equal(package, second.Package);
        Assert.Equal(package.Instructions, second.Instructions);
        var owner = new ToolAgent(Template.Writing, first.Id, 1);
        var other = new ToolAgent(Template.Writing, second.Id, 1);
        Assert.True(session.Tools.SetPermission(owner, ToolRegistry.Statistics, ToolPermission.Allowed));
        Assert.False(session.Tools.SetPermission(other, ToolRegistry.Statistics, ToolPermission.Allowed));
        Assert.NotEqual(ToolPermission.Allowed, session.Tools.Permission(other, ToolRegistry.Statistics));
        Assert.Throws<PackageException>(() => session.Agents.Install(package with { Name = "Changed" }, true,
            "Third", "", "Test", Model, false, new(Blocked: (BlockedTools)15)));
        Assert.Throws<PackageException>(() => session.Agents.SaveProfile(second, second.Name, "", "Test", Model, true, new()));
        Assert.Equal(2, store.Profiles().Count);
        var pending = Submit("private text", first);
        (await cloud.Next()).Finish();
        var result = await pending;
        await vm.Reload();
        Assert.Equal(1, vm.ResolveAgent(first.Id.ToString())!.Today.Calls);
        Assert.Equal(0, vm.ResolveAgent(second.Id.ToString())!.Today.Calls);
        Assert.Empty(vm.ResolveAgent(second.Id.ToString())!.Tasks);
        var changed = session.Agents.SaveProfile(first, "Renamed", "", "New prompt", Model);
        Assert.Equal(package, changed.Package);
        session.Agents.Remove(changed);
        Assert.Equal(second, Assert.Single(store.Profiles()));
        Assert.Equal("Synthetic result", store.Result(result.TaskId!.Value));
        Assert.True(File.Exists(path));
        Assert.Equal(1, cloud.Submissions);
    }

    [Fact]
    public async Task PackageExportUsesOnlyReviewedFieldsAndNeverOverwrites()
    {
        var vm = new WritingViewModel(session, packageFiles: new LocalDocuments(root));
        await vm.InitializeAsync();
        var profile = session.Agents.SaveProfile(null, "Private", "Purpose", "Secret notes", Model,
            options: new(DailyCalls: 123456));
        vm.Draft = "Do not include this draft";
        var path = Path.Combine(root, "share.nervos");
        Assert.True(vm.BeginShare(profile));
        Assert.False(vm.SavePackage(path));
        foreach (var secret in new[] { @"C:\Users\Private\example.txt", @"\\server\private", "sk-secret-123456789", "API_KEY=private", "Bearer secret" })
        {
            vm.ShareInstructions = secret;
            vm.ShareReviewed = true;
            Assert.False(vm.SavePackage(path));
            Assert.False(File.Exists(path));
        }
        vm.ShareInstructions = "Explain";
        vm.ShareReviewed = true;
        Assert.True(vm.SavePackage(path), vm.ShareMessage);
        var original = File.ReadAllText(path);
        foreach (var excluded in new[] { profile.Id.ToString(), profile.Target.Model, "123456", vm.Draft, "Secret notes", "grant", "permission", "history", "connection" })
            Assert.DoesNotContain(excluded, original);
        vm.ShareReviewed = true;
        Assert.False(vm.SavePackage(path));
        Assert.Equal(original, File.ReadAllText(path));
        Assert.Equal("Secret notes", Assert.Single(store.Profiles()).Instructions);
        Assert.False(vm.OpenPackage(path));
        Assert.Equal("Do not include this draft", vm.Draft);
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public Task PackageDesktopJourney() => TrayJourneyTests.OnDispatcher(async () =>
    {
        var appearance = new Appearance(new SqlitePreferences(root));
        var vm = new WritingViewModel(session, packageFiles: new LocalDocuments(root));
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
            var dir = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "E6"));
            using var file = File.Create(Path.Combine(dir.FullName, name + ".png"));
            encoder.Save(file);
        }
        try
        {
            window.Show();
            window.MyAgents.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var path = Path.Combine(root, "agent.nervos");
            File.WriteAllText(path, "Invalid archive");
            Assert.True(window.InstallPackageLink.IsVisible);
            window.ReviewPackage(path);
            await Capture("Rejected");
            Assert.False(vm.EditorOpen);
            File.WriteAllBytes(path, Example().Encode());
            window.ReviewPackage(path);
            await Capture("Review");
            Assert.True(window.InstallCheck.IsVisible && window.SetupAdvanced.IsExpanded);
            Assert.False(window.InstallCheck.IsChecked);
            Assert.Equal(Example().Instructions, window.SetupInstructions.Text);
            Assert.Null(window.SetupModel.SelectedItem);
            window.SetupModel.SelectedItem = Model;
            window.InstallCheck.IsChecked = true;
            window.SetupDocuments.IsChecked = true;
            Assert.False(window.InstallCheck.IsChecked);
            Assert.False(window.SetupSave.IsEnabled);
            window.InstallCheck.IsChecked = true;
            await Capture("Access", true);
            Assert.Contains(Model.Model, window.SetupSummaryModel.Text);
            Click(window.SetupSave);
            await TrayJourneyTests.Until(() => !vm.Busy);
            Assert.False(vm.EditorOpen, vm.EditorMessage);
            var instance = Assert.Single(store.Profiles());
            Assert.True(instance.AllowDocuments);
            await Capture("Saved");
            shell.ChangeTheme.Execute(null);
            await TrayJourneyTests.Until(() => !shell.Busy);
            window.Width = 700;
            window.Height = 810;
            Click(Visuals<Button>(window.TaskPanel).Single(b => b.Content as string == "← My Agents"));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            window.AgentKind.SelectedIndex = 4;
            await Capture("Installed");
            Assert.Single(vm.Cards("", 4, 0));
            Assert.Empty(vm.Cards("", 2, 0));
            Click(Visuals<Button>(window.Cards).Single(b => b.Content as string == "Manage" &&
                b.DataContext is WritingViewModel.AgentRow row && row.Id == instance.Id.ToString()));
            await Capture("Profile");
            Click(Visuals<Button>(window.ProfilePanel).Single(b => b.Content as string == "Export package"));
            await Capture("Export");
            Assert.False(window.ShareSave.IsEnabled);
            window.ShareCheck.IsChecked = true;
            Assert.True(window.ShareSave.IsEnabled);
            window.SharePrompt.Text = "Summarize in three bullets.";
            Assert.False(window.ShareSave.IsEnabled);
            window.ShareCheck.IsChecked = true;
            Assert.True(vm.SavePackage(Path.Combine(root, "new.nervos")), vm.ShareMessage);
            await Capture("Exported", true);
            Click(Visuals<Button>(window.SharePanel).Single(b => b.Content as string == "Back to My Agents"));
            window.ReviewPackage(path);
            await Capture("Second");
            Assert.Equal("Reading notes (2)", window.SetupName.Text);
            Click(Visuals<Button>(window.TaskPanel).Single(b => b.Content as string == "Cancel" && b.IsVisible));
            Assert.True(window.DirectoryPanel.IsVisible);
            Assert.Single(store.Profiles());
            Assert.Equal(0, cloud.Submissions);
        }
        finally { window.EndSession(); window.Close(); await vm.Reload(); }
    });
}
