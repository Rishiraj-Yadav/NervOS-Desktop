using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NervOS.Application.Engine;
using NervOS.Application.Settings;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure.Documents;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Security;
using Xunit;
using static NervOS.IntegrationTests.CandidateAccessibilityTests;

namespace NervOS.IntegrationTests;

[Collection("Windows lifecycle")]
public sealed class RedesignTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public Task LargeLibraryUsesMetadataAndVirtualizedRows() => TrayJourneyTests.OnDispatcher(async () =>
    {
        var root = Directory.CreateTempSubdirectory("NervOS-Scale-").FullName;
        var appearance = new Appearance(new SqlitePreferences(root));
        var theme = await appearance.LoadAsync();
        var cloud = new ControlledCloud();
        var vm = new WritingViewModel(new AgentEngine(new WritingStore(root), new WindowsCredentials(root), cloud));
        using (var db = SqlitePreferences.Connect(Path.Combine(root, "Data", "nervos.db"), Microsoft.Data.Sqlite.SqliteOpenMode.ReadWrite))
        using (var command = db.CreateCommand())
        {
            command.CommandText = """
                WITH RECURSIVE rows(n) AS (SELECT 1 UNION ALL SELECT n+1 FROM rows WHERE n < 10000)
                INSERT INTO Tasks(Id,ReviewId,Revision,Agent,AgentId,Provider,Model,Stage,Failure,UpdatedUtc)
                SELECT printf('00000000-0000-0000-0000-%012d',n),printf('00000001-0000-0000-0000-%012d',n),
                    '00000000-0000-0000-0000-000000000001','Reused',
                    printf('00000002-0000-0000-0000-%012d',n%2),0,'gpt-5.4-mini',2,0,'2025-02-01 00:00:00'
                FROM rows;
                INSERT INTO Results(TaskId,Text,SourceName) SELECT Id,'output marker','report.txt' FROM Tasks;
                """;
            command.ExecuteNonQuery();
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        await vm.InitializeAsync();
        output.WriteLine($"Restore and index 10,000 tasks: {watch.ElapsedMilliseconds} ms");
        var window = new MainWindow(new ShellViewModel(appearance, theme, vm));
        try
        {
            window.Show();
            var reused = vm.AgentFilters.Where(label => label.StartsWith("Reused")).ToList();
            Assert.Equal(2, reused.Count);
            vm.AgentFilter = reused[0];
            Assert.Equal(5000, vm.Filtered.Count());
            Assert.Single(vm.Filtered.Select(e => e.AgentId).Distinct());
            vm.ResultAgent = reused[1];
            Assert.Equal(5000, vm.VisibleResults.Count());
            Assert.NotEqual(vm.Filtered.First().AgentId, vm.VisibleResults.First().AgentId);
            Assert.Empty(vm.Search("output marker"));
            watch.Restart();
            Assert.Equal(10000, vm.Search("report").Count());
            output.WriteLine($"Metadata search with 10,000 matches: {watch.ElapsedMilliseconds} ms");
            window.Results.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.InRange(Visuals<Button>(window.ResultList).Count(), 1, 60);
            window.ResultQuery.Text = "nomatch";
            Assert.True(vm.NoResultsMatch);
            Visuals<Button>(window).First(b => b.Content as string == "Clear filters").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(10000, vm.VisibleResults.Count());
            Assert.Equal(0, cloud.Submissions + cloud.Checks);
        }
        finally
        {
            window.EndSession();
            window.Close();
            // Closed detaches queue events. Drain pending serialized reads before deleting the fixture.
            await vm.Reload();
            Directory.Delete(root, true);
        }
    });

    [Fact]
    public Task RenderWorkspace() => TrayJourneyTests.OnDispatcher(async () =>
    {
        var root = Directory.CreateTempSubdirectory("NervOS-Render-").FullName;
        var prefs = new SqlitePreferences(root);
        var appearance = new Appearance(prefs);
        var cloud = new ControlledCloud();
        var theme = await appearance.LoadAsync();
        var vm = new WritingViewModel(new AgentEngine(new WritingStore(root), new WindowsCredentials(root), cloud, documents: new LocalDocuments(root)));
        await vm.InitializeAsync();
        var shell = new ShellViewModel(appearance, theme, vm);
        var window = new MainWindow(shell);
        window.Show();
        async Task Layout()
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
        }
        async Task Capture(string name)
        {
            await Layout();
            var tabs = window.Tabs;
            Assert.True(Visuals<Button>(tabs).Any());
            var image = new RenderTargetBitmap((int)tabs.ActualWidth, (int)tabs.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(tabs);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Phase10"));
            using var file = File.Create(Path.Combine(folder.FullName, name + ".png"));
            encoder.Save(file);
        }
        void Click(string label) => Visuals<Button>(window).First(b => b.Content as string == label)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        try
        {
            await Capture("Welcome");
            await vm.ConnectAsync("synthetic", false);
            cloud.Response.SetResult(new(Failure.None, "Workshop notes\n\nThe design group agreed to test the revised library layout on Friday.\n\nNext steps\n• Prepare the reading list.\n• Confirm the workshop room.\n• Share feedback on Monday."));
            foreach (var agent in vm.Choices)
            {
                vm.Current = agent;
                var fileName = Path.Combine(root, agent.Template + " workshop.txt");
                File.WriteAllText(fileName, "Workshop planning fixture");
                await vm.ImportAsync([fileName]);
                Assert.True(vm.HasDocument);
                vm.Prepare();
                vm.Consent = true;
                await vm.SubmitAsync();
            }
            Assert.Equal(3, vm.SavedCount);
            vm.Edit(true, false);
            vm.Name = "Project Reviewer";
            vm.Purpose = "Identify risks and suggest practical next steps.";
            vm.Prompt = "List risks, assumptions and next steps.";
            vm.EditorTarget = vm.Target;
            await vm.SaveAsync();
            Assert.False(vm.EditorOpen);
            for (int i = 0; i < 3; i++)
            {
                (window.Width, window.Height) = i switch { 0 => (1000, 660), 1 => (700, 460), _ => (1440, 900) };
                if (i > 0) { shell.ChangeTheme.Execute(null); await TrayJourneyTests.Until(() => !shell.Busy); }
                foreach (TabItem tab in window.Tabs.Items)
                {
                    tab.IsSelected = true;
                    await Layout();
                    if (tab == window.Results) await vm.OpenAsync(vm.Results.First());
                    await Capture($"{tab.Header}-{window.Width}");
                    if (tab == window.MyAgents)
                    {
                        Click("New task");
                        vm.Draft = "The group will test the new layout on Friday and share feedback on Monday.";
                        vm.Prepare();
                        Assert.True(vm.Reviewing);
                        await Layout();
                        Visuals<ScrollViewer>(window.Tabs).First(s => s.Name == "Page").ScrollToEnd();
                        await Capture($"Review-{window.Width}");
                        vm.Cancel();
                        vm.Draft = "";
                        Click("← My Agents");
                    }
                }
            }
            var search = (TextBox)window.Tabs.Template.FindName("Query", window.Tabs);
            var hits = (ListBox)window.Tabs.Template.FindName("Hits", window.Tabs);
            var popup = (System.Windows.Controls.Primitives.Popup)window.Tabs.Template.FindName("Matches", window.Tabs);
            void KeyPress(Key key) => search.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(window)!, Environment.TickCount, key)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            vm.Draft = "Preserve this draft";
            search.Focus();
            search.Text = "Study Buddy";
            await Layout();
            Assert.True(popup.IsOpen);
            Assert.Equal(2, hits.Items.Count);
            KeyPress(Key.Down);
            Assert.Equal(1, hits.SelectedIndex);
            KeyPress(Key.Up);
            KeyPress(Key.Enter);
            await Layout();
            Assert.True(window.ProfilePanel.IsVisible);
            Assert.Equal(Core.Agents.AgentKeys.Study, Assert.IsType<WritingViewModel.AgentRow>(window.ProfilePanel.DataContext).Id);
            window.ProfileBack.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Layout();
            Assert.Equal("Study Buddy", search.Text);
            Assert.True(search.IsKeyboardFocused);
            KeyPress(Key.Enter);
            await Layout();
            Assert.True(window.ProfilePanel.IsVisible);
            Assert.Equal("Preserve this draft", vm.Draft);
            search.Focus();
            search.Text = "not found";
            Assert.Empty(hits.Items);
            KeyPress(Key.Escape);
            Assert.False(popup.IsOpen);
            Assert.True(search.IsKeyboardFocused);
            Assert.Equal(1, cloud.Checks);
            Assert.Equal(3, cloud.Submissions);
            await Capture("Details");
            search.Text = "Study workshop.txt";
            KeyPress(Key.Enter);
            await TrayJourneyTests.Until(() => vm.ShowingResult);
            var study = vm.Results.Single(e => e.AgentName == "Study Buddy");
            Assert.Equal(study.Id, vm.Opened?.Id);
            await vm.Reload();
            Assert.Equal(study.Id, vm.Opened?.Id);
            window.ResultQuery.Text = "Writing workshop.txt";
            Assert.False(vm.ShowingResult);
            Assert.Single(vm.VisibleResults);
            Click("Clear filters");
            window.Sort.SelectedIndex = 1;
            Assert.Equal(vm.Results.Reverse(), vm.VisibleResults);
            Assert.Equal(1, cloud.Checks);
            Assert.Equal(3, cloud.Submissions);
            vm.Draft = "";
            window.Home.IsSelected = true;
            cloud.Response = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var held = new List<Task>();
            foreach (var choice in vm.Choices)
            {
                vm.Current = choice;
                vm.Draft = "Synthetic work";
                vm.Prepare();
                vm.Consent = true;
                Assert.True(vm.CanSubmit);
                held.Add(vm.SubmitAsync());
                await TrayJourneyTests.Until(() => vm.Idle);
            }
            await TrayJourneyTests.Until(() => vm.Running == 1 && vm.Queued == 3);
            Assert.True(vm.Full);
            await Capture("Queue");
            Visuals<Button>(window).First(b => b.Tag as string == "Queued").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(window.Activity.IsSelected);
            Assert.Equal([1, 2, 3], vm.Filtered.Select(e => e.Position));
            await vm.CancelAsync();
            cloud.Response.SetResult(new(Failure.None, "late"));
            await Task.WhenAll(held);
            Assert.Equal(4, cloud.Submissions);
        }
        finally
        {
            window.EndSession();
            window.Close();
            // Closed detaches queue events. Drain pending serialized reads before deleting the fixture.
            await vm.Reload();
            Directory.Delete(root, true);
        }
    });
}
