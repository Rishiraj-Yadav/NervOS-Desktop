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
    private AgentProfile InstallOld(string name, string? prompt = null)
    {
        var package = Example();
        return session.Agents.Install(package, true, name, package.Purpose, prompt ?? package.Instructions,
            Model, true, new(Blocked: BlockedTools.External, DailyCalls: 7));
    }

    private static AgentPackage LatestSample() => AgentPackage.Decode(File.ReadAllBytes(Path.Combine(
        AppContext.BaseDirectory, "../../../../../samples/reading-notes-1.2.0.nervos")));

    private AgentProfile Apply(PackageChange change, bool approved = true) => session.Agents.ApplyChange(change, approved,
        change.Original.Name, change.Purpose, change.Instructions, change.Original.Target, change.Documents, change.Options);

    [Fact]
    public async Task CatalogUpgradeAndRollbackKeepSeparateAgentsAndResults()
    {
        await Connect();
        var first = InstallOld("First", "My own instructions");
        var second = InstallOld("Second");
        var owner = new ToolAgent(Template.Writing, first.Id, first.Version);
        Assert.True(session.Tools.SetPermission(owner, ToolRegistry.Statistics, ToolPermission.Allowed));
        var work = Submit("Synthetic", first);
        (await cloud.Next()).Finish();
        var task = await work;
        var managers = session.Agents;
        managers.KeepTemplate(first);
        var next = managers.Catalog.Single(x => x.Bundled && x.Package.Id == first.Package!.Id).Package;
        var change = new PackageChange(first, next, false);
        Assert.Contains("File details", change.Removed);
        Assert.Throws<PackageException>(() => Apply(change, false));
        var upgraded = Apply(change);
        Assert.Equal(first.Id, upgraded.Id);
        Assert.Equal(7, upgraded.Options.DailyCalls);
        Assert.Equal("My own instructions", upgraded.Instructions);
        Assert.Equal(next, upgraded.Package);
        Assert.Equal(ToolPermission.Ask, session.Tools.Permission(new(Template.Writing, first.Id, upgraded.Version), ToolRegistry.Statistics));
        Assert.Equal(ToolPermission.Denied, session.Tools.Permission(owner, ToolRegistry.Statistics));
        Assert.Equal(second, store.Profiles().Single(p => p.Id == second.Id));
        Assert.Throws<NervOS.Application.Ports.StorageException>(() => Apply(change));
        managers.Remove(second);
        Assert.Throws<PackageException>(() => managers.RemoveTemplate(first.Package!));
        session.Restore();
        var loaded = Assert.Single(managers.Profiles);
        Assert.Equal(upgraded, loaded);
        Assert.Equal(first.Package, Assert.Single(store.Templates()));
        var rollback = new PackageChange(loaded, first.Package!, true);
        Assert.Contains("File details", rollback.Added);
        Assert.True(rollback.Options.Blocked.HasFlag(BlockedTools.FileDetails));
        var restored = Apply(rollback);
        Assert.Null(restored.Previous);
        Assert.Equal(first.Package, restored.Package);
        Assert.Equal(first.Instructions, restored.Instructions);
        Assert.Throws<PackageException>(() => managers.RemoveTemplate(first.Package!));
        managers.Remove(restored);
        managers.RemoveTemplate(first.Package!);
        Assert.Empty(store.Templates());
        Assert.Equal("Synthetic result", store.Result(task.TaskId!.Value));
        Assert.Equal(1, cloud.Submissions);
    }

    [Fact]
    public async Task CatalogRejectsWrongUpdatesAndFailedWritesPreserveRunningVersion()
    {
        await Connect();
        var old = InstallOld("Unchanged");
        var sample = LatestSample();
        foreach (var candidate in new[] { sample with { Id = Guid.NewGuid() }, sample with { Publisher = "Other" },
            sample with { Version = "1.0.0" }, sample with { Version = "0.9.0" } })
            Assert.Throws<PackageException>(() => Apply(new(old, candidate, false)));
        Assert.Throws<PackageException>(() => Apply(new(old, sample, true)));
        Assert.Throws<PackageException>(() => session.Agents.RemoveTemplate(TemplateCatalog.Bundled[0].Package));
        Assert.True(PackageChange.Newer(sample with { Version = "1.10.0" }, sample));
        using (var db = SqlitePreferences.Connect(Path.Combine(root, "Data", "nervos.db"), Microsoft.Data.Sqlite.SqliteOpenMode.ReadWrite))
        using (var command = db.CreateCommand())
        {
            command.CommandText = "CREATE TRIGGER block_change AFTER UPDATE ON Agents BEGIN SELECT RAISE(ABORT, 'synthetic'); END;";
            command.ExecuteNonQuery();
        }
        Assert.Throws<NervOS.Application.Ports.StorageException>(() => Apply(new(old, sample, false)));
        Assert.Equal(old, Assert.Single(store.Profiles()));
        Assert.Equal(old, Assert.Single(session.Agents.Profiles));
        var run = Submit("still works", old);
        (await cloud.Next()).Finish();
        Assert.Equal(Failure.None, (await run).Failure);
    }

    [Fact]
    public async Task CatalogLocalUpdateOffersNewAccessOffAndNeverAutoInstalls()
    {
        var vm = new WritingViewModel(session, packageFiles: new LocalDocuments(root));
        await vm.InitializeAsync();
        var bundled = session.Agents.Catalog.Single(x => x.Package.Id == Example().Id).Package;
        var old = session.Agents.Install(bundled, true, "My agent", bundled.Purpose, bundled.Instructions,
            Model, true, new(Blocked: BlockedTools.External | BlockedTools.FileDetails));
        vm.SelectVersion(old);
        var path = Path.Combine(root, "update.nervos");
        File.WriteAllBytes(path, LatestSample().Encode());
        Assert.True(vm.ReviewChange(false, path));
        Assert.Contains("File details", vm.ChangeSummary);
        Assert.False(vm.MetadataEnabled);
        vm.PackageReviewed = true;
        vm.MetadataEnabled = true;
        Assert.False(vm.PackageReviewed);
        await vm.SaveAsync();
        Assert.Equal(old, Assert.Single(store.Profiles()));
        vm.PackageReviewed = true;
        File.WriteAllText(path, "changed");
        await vm.SaveAsync();
        Assert.Equal("1.2.0", Assert.Single(store.Profiles()).Package!.Version);
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public async Task CatalogCustomInstructionsAndPendingGrantsNeedFreshReview()
    {
        var old = InstallOld("Study", "Keep my prompt");
        var vm = new WritingViewModel(session);
        await vm.InitializeAsync();
        var owner = new ToolAgent(Template.Writing, old.Id, old.Version);
        session.Tools.Request(owner, ToolRegistry.Statistics, "Synthetic notes");
        Assert.NotNull(session.Tools.Pending);
        vm.SelectVersion(old);
        Assert.True(vm.ReviewChange(false));
        Assert.Equal(old.Instructions, vm.Prompt);
        Assert.True(vm.UseTemplateAvailable);
        vm.PackageReviewed = true;
        vm.UseTemplateInstructions();
        Assert.False(vm.PackageReviewed);
        Assert.Equal(vm.IncomingPrompt, vm.Prompt);
        vm.PackageReviewed = true;
        await vm.SaveAsync();
        Assert.False(vm.EditorOpen, vm.EditorMessage);
        Assert.Null(session.Tools.Pending);
        var saved = Assert.Single(store.Profiles());
        Assert.Equal(saved.Package!.Instructions, saved.Instructions);
        Assert.Equal(old.Instructions, saved.Previous!.Instructions);
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public Task CatalogDesktopJourney() => TrayJourneyTests.OnDispatcher(async () =>
    {
        var appearance = new Appearance(new SqlitePreferences(root));
        var vm = new WritingViewModel(session, packageFiles: new LocalDocuments(root));
        await vm.InitializeAsync();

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
            var dir = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "E7"));
            using var file = File.Create(Path.Combine(dir.FullName, name + ".png"));
            encoder.Save(file);
        }
        try
        {
            window.Show();
            window.MyAgents.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Click(window.TemplateLink);
            await Capture("Catalog");
            Assert.Equal(6, vm.Templates.Count);
            window.CategoryPicker.SelectedIndex = 1;
            window.LibrarySearch.Text = "quiz";
            await Capture("Search");
            Assert.Equal("Practice quiz", Assert.Single(vm.Templates).Package.Name);
            window.LibrarySearch.Text = "unavailable";
            Assert.Empty(vm.Templates);
            Click(Visuals<Button>(window.CatalogPanel).Single(b => b.Content as string == "Clear filters"));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Click(Visuals<Button>(window.LibraryList).First(b => b.Content as string == "Review template"));
            await Capture("Install");
            Assert.True(vm.Installing);
            Assert.Null(vm.EditorTarget);
            window.SetupModel.SelectedItem = Model;
            window.InstallCheck.IsChecked = true;
            Click(window.SetupSave);
            await TrayJourneyTests.Until(() => !vm.Busy);
            Assert.False(vm.EditorOpen, vm.EditorMessage);
            Assert.Equal("1.1.0", Assert.Single(store.Profiles()).Package!.Version);
            var old = InstallOld("Personal notes");
            await vm.Reload();
            Click(Visuals<Button>(window.TaskPanel).Single(b => b.Content as string == "← My Agents"));
            window.AgentKind.SelectedIndex = 4;
            async Task Versions()
            {
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Click(Visuals<Button>(window.Cards).Single(b => b.Content as string == "Manage" &&
                    b.DataContext is WritingViewModel.AgentRow row && row.Id == old.Id.ToString()));
                Click(window.VersionsLink);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }
            await Versions();
            await Capture("Versions");
            Click(window.KeepTemplate);
            Assert.False(vm.CanKeep);
            Click(window.ReviewLatest);
            window.ComparePrompts.IsExpanded = true;
            await Capture("Changes");
            Assert.False(window.SetupSave.IsEnabled);
            window.InstallCheck.IsChecked = true;
            Click(window.SetupSave);
            await TrayJourneyTests.Until(() => !vm.Busy);
            Assert.False(vm.EditorOpen, vm.EditorMessage);
            shell.ChangeTheme.Execute(null);
            await TrayJourneyTests.Until(() => !shell.Busy);
            window.Width = 700;
            window.Height = 820;
            Click(Visuals<Button>(window.TaskPanel).Single(b => b.Content as string == "← My Agents"));
            await Versions();
            await Capture("Updated");
            Click(window.RestorePackage);
            await Capture("Rollback");
            window.InstallCheck.IsChecked = true;
            Click(window.SetupSave);
            await TrayJourneyTests.Until(() => !vm.Busy);
            Assert.Equal("1.0.0", vm.Current.Agent!.Package!.Version);
            Click(Visuals<Button>(window.TaskPanel).Single(b => b.Content as string == "← My Agents"));
            Click(window.TemplateLink);
            window.CategoryPicker.SelectedIndex = 4;
            await Capture("Saved");
            Assert.False(Assert.Single(vm.Templates).Removable);
            window.CategoryPicker.SelectedIndex = 0;
            await Capture("Compact");
            window.ApplyTheme(true);
            await Capture("Contrast");
            Assert.Equal(0, cloud.Submissions);
        }
        finally { window.EndSession(); window.Close(); await vm.Reload(); }
    });
}
