using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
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
using Xunit.Abstractions;
using static NervOS.IntegrationTests.TrayJourneyTests;

namespace NervOS.IntegrationTests;

[Collection("Windows lifecycle")]
public sealed class CandidateJourneyTests(ITestOutputHelper evidence) : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("NervOS-Candidate-").FullName;
    private readonly ControlledCloud cloud = new();
    private const string Key = "synthetic-private-key-8e03";
    private const string Source = "lecture-private-f19.pdf";
    private const string Lecture = "Lecture c81. Sunlight warms water. Evaporation forms vapor. Cooling causes condensation. Rain returns water to rivers.";
    private const string Result = "Synthetic-notes-b391";
    private string At(string name) => Path.Combine(root, name);
    public void Dispose() => Directory.Delete(root, true);

    private WritingViewModel Create() => new(new AgentEngine(new WritingStore(root),
        new WindowsCredentials(root), cloud, documents: new LocalDocuments(root)));

    private static Task Approve(WritingViewModel vm, string text)
    {
        vm.Draft = text;
        vm.Prepare();
        Assert.True(vm.Reviewing);
        Assert.False(vm.CanSubmit);
        vm.Consent = true;
        Assert.True(vm.CanSubmit);
        return vm.SubmitAsync();
    }

    private void CheckRetention(string alert, string exported, string notes)
    {
        var markers = new[] { Key, "Lecture c81", Source, Result, root };
        void Exclude(string text, params string[] forbidden)
        {
            foreach (var marker in forbidden)
                Assert.False(text.Contains(marker, StringComparison.Ordinal), "Retention boundary violation");
        }
        Exclude(alert, markers);
        Assert.True(exported == notes);
        Exclude(exported, Key, "Lecture c81", Source, root);
        if (Directory.Exists(At("Logs")))
            foreach (var file in Directory.EnumerateFiles(At("Logs"), "*", SearchOption.AllDirectories))
                Exclude(File.ReadAllText(file), markers);

        var dbPath = At(@"Data\nervos.db");
        Exclude(Encoding.UTF8.GetString(File.ReadAllBytes(dbPath)), Key, "Lecture c81", root);
        using var db = SqlitePreferences.Connect(dbPath, SqliteOpenMode.ReadOnly);
        foreach (var table in new[] { "Preferences", "Connections", "Agents", "Tasks", "TaskEvents", "Results" })
        {
            using var command = db.CreateCommand();
            command.CommandText = $"SELECT * FROM {table}";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                for (int i = 0; i < reader.FieldCount; i++)
                {
                    var value = reader.GetValue(i).ToString() ?? "";
                    if (table == "Results" && reader.GetName(i) == "Text") Assert.True(value == notes);
                    else if (table == "Results" && reader.GetName(i) == "SourceName") Assert.True(value == Source);
                    else Exclude(value, markers);
                }
            }
        }
    }

    [Theory]
    [InlineData(Template.Writing, "without losing facts")]
    [InlineData(Template.Study, "one sentence per answer")]
    [InlineData(Template.Document, "two sentences")]
    public async Task OutputChangeRequiresNewReviewAndSendsOnlyTheDisplayedInstructions(Template template, string phrase)
    {
        new SqlitePreferences(root).Open();
        var vm = Create();
        await vm.InitializeAsync();
        await vm.ConnectAsync(Key, false);
        vm.Current = vm.Choices.Single(c => c.Template == template);
        vm.Draft = Lecture;
        vm.Prepare();
        Assert.Equal(template.Describe().Prompt, vm.Instructions);
        vm.Consent = true;
        Assert.True(vm.CanSubmit);
        vm.Concise = true;
        Assert.False(vm.Reviewing);
        Assert.False(vm.Consent);
        await vm.SubmitAsync();
        Assert.Equal(0, cloud.Submissions);
        vm.Edit(false, true);
        Assert.Contains(phrase, vm.Prompt);
        vm.CloseEditor();
        Assert.Equal(Lecture, vm.Draft);
        vm.Prepare();
        var shown = vm.Instructions;
        Assert.Contains(phrase, shown);
        Assert.False(vm.CanSubmit);
        vm.Consent = true;
        cloud.Response.SetResult(new(Failure.None, Result));
        await vm.SubmitAsync();
        Assert.Equal(shown, cloud.Submitted!.Prompt);
        Assert.Equal(Lecture, cloud.Submitted.Text);
        Assert.Equal(1, cloud.Submissions);
        Assert.True(vm.HasWork);
        Assert.Equal("Home", vm.HomeTitle);
        Assert.Equal("Saved results 1  ·  Tasks 1  ·  Custom agents 0", vm.StorageSummary);
        vm.Current = vm.Choices.First(c => c.Template != template);
        Assert.False(vm.Concise);
    }

    [Fact]
    public Task WelcomeRoutesPreserveDraftAndRespectLocalOnly() => OnDispatcher(async () =>
    {
        var appearance = new Appearance(new SqlitePreferences(root));
        var theme = await appearance.LoadAsync();
        var vm = Create();
        await vm.InitializeAsync();
        var window = new MainWindow(new ShellViewModel(appearance, theme, vm));
        window.Show();
        async Task Press(string label)
        {
            window.UpdateLayout();
            var button = CandidateAccessibilityTests.Visuals<Button>(window)
                .First(b => b.Content as string == label);
            Assert.True(button.IsEnabled);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        try
        {
            Assert.Equal("Welcome to NervOS", vm.HomeTitle);
            await Press("Connect cloud model");
            Assert.True(window.Settings.IsSelected);
            Assert.True(window.CloudModels.IsKeyboardFocusWithin);
            var settings = CandidateAccessibilityTests.Visuals<TextBlock>(window).Select(t => t.Text).ToList();
            Assert.Contains("About NervOS", settings);
            Assert.Contains(settings, text => text.StartsWith("NervOS Desktop ") && text.Contains("Windows x64") && !text.Contains("Unknown"));
            Assert.Contains(vm.StorageSummary, settings);
            await Press("Return to My Agents");
            Assert.True(window.MyAgents.IsSelected);
            vm.Draft = Lecture;
            window.Home.IsSelected = true;
            await Press("Set up Ollama");
            Assert.True(window.CheckLocal.IsKeyboardFocusWithin);
            await vm.TogglePrivacyAsync();
            window.Home.IsSelected = true;
            await Press("Connect cloud model");
            Assert.True(window.PrivacyButton.IsKeyboardFocusWithin);
            Assert.False(window.CloudModels.IsEnabled);
            Assert.True(vm.LocalOnly);
            await Press("Manage results");
            Assert.True(window.Results.IsSelected);
            await Press("Resume draft");
            Assert.True(window.MyAgents.IsSelected);
            Assert.Equal(Lecture, vm.Draft);
            await Press("Customize a copy");
            Assert.True(vm.EditorOpen);
            Assert.Equal(Review.Instructions, vm.Prompt);
            Assert.True(vm.CopyWithDraft);
            vm.CloseEditor();
            Assert.Equal(Lecture, vm.Draft);
            window.Settings.IsSelected = true;
            await Press("Manage history");
            Assert.True(window.Activity.IsSelected);
            Assert.Empty(vm.History);
            Assert.Equal(0, cloud.Checks);
            Assert.Equal(0, cloud.Submissions);
        }
        finally { window.EndSession(); window.Close(); }
    });

    [Fact]
    public Task A_LectureThroughTrayAlertExportAndOfflineReopen() => OnDispatcher(async () =>
    {
        var path = DocumentTests.WritePdf(At(Source), lecture: Lecture);
        (string Question, string Answer)[] quiz =
        [
            ("What provides heat?", "Sunlight"), ("What warms up?", "Water"),
            ("What forms vapor?", "Evaporation"), ("What is produced?", "Water vapor"),
            ("What triggers condensation?", "Cooling"), ("What follows cooling?", "Condensation"),
            ("What returns water?", "Rain"), ("Where does rain return it?", "Rivers"),
            ("Which comes first, warming or cooling?", "Warming"), ("Which process follows warming?", "Evaporation")
        ];
        var notes = $"# {Result}\nRevision notes\nWarm water evaporates. Vapor condenses as it cools. Rain feeds rivers.\n" +
            string.Join("\n", quiz.Select((q, i) => $"Question {i + 1}. {q.Question}")) +
            "\nAnswer key\n" + string.Join("\n", quiz.Select((q, i) => $"Answer {i + 1}. {q.Answer}"));
        var clock = Stopwatch.StartNew();
        var appearance = new Appearance(new SqlitePreferences(root));
        var theme = await appearance.LoadAsync();
        var vm = Create();
        await vm.InitializeAsync();
        var window = new MainWindow(new ShellViewModel(appearance, theme, vm));
        window.Show();
        window.AttachTray();
        try
        {
            window.Settings.IsSelected = true;
            await vm.ConnectAsync(Key, false);
            var setup = clock.Elapsed;
            window.MyAgents.IsSelected = true;
            vm.Current = vm.Choices.Single(c => c.Template == Template.Study);
            var drop = new DataObject();
            drop.SetData(DataFormats.FileDrop, new[] { path }, false);
            await vm.ImportDropAsync(drop);
            Assert.True(vm.Draft == Lecture);
            var task = Approve(vm, vm.Draft);
            await cloud.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Contains("ten numbered review questions", cloud.Submitted!.Prompt);
            Assert.True(cloud.Submitted.Text == Lecture);
            window.Close();
            Assert.False(window.IsVisible);
            await Until(() => vm.Options.TrayExplained || vm.LifecycleStatus.Length > 0);
            Assert.True(vm.Options.TrayExplained, vm.LifecycleStatus);
            cloud.Response.SetResult(new(Failure.None, notes));
            await task;
            var notice = Assert.IsType<Button>(window.Notice!.Content);
            var alert = window.Notice.Title + (string)notice.Content;
            notice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Until(() => vm.Opened != null && vm.Idle);
            var total = clock.Elapsed;
            Assert.True(window.IsVisible && window.Results.IsSelected);
            Assert.True(vm.SavedText == notes);
            Assert.Equal(10, vm.SavedText.Split('\n').Count(line => line.StartsWith("Question ")));
            Assert.Equal(10, vm.SavedText.Split('\n').Count(line => line.StartsWith("Answer ") && line != "Answer key"));
            evidence.WriteLine($"automated first visible result {total.TotalMilliseconds:F0} ms, setup through fake check {setup.TotalMilliseconds:F0} ms, held fake provider {cloud.Elapsed.TotalMilliseconds:F0} ms");
            var export = At("study.md");
            Assert.Equal(ExportState.Saved, await vm.ExportAsync(true, export, () => false));
            CheckRetention(alert, File.ReadAllText(export), notes);
        }
        finally { window.EndSession(); window.Close(); }
        new SqlitePreferences(root).Open();
        var offline = Create();
        await offline.InitializeAsync();
        Assert.False(offline.Ready);
        var saved = Assert.Single(offline.Results);
        Assert.True(saved.SourceName == Source);
        await offline.OpenAsync(saved);
        Assert.True(offline.SavedText == notes);
        Assert.Equal(1, cloud.Checks);
        Assert.Equal(1, cloud.Submissions);
    });

    [Fact]
    public async Task B_ReviewerRevisionAndRemovalPreserveEarlierResults()
    {
        new SqlitePreferences(root).Open();
        var vm = Create();
        await vm.InitializeAsync();
        vm.Navigate(true);
        await vm.ConnectAsync(Key, false);
        vm.Edit(true, false);
        vm.Name = "Project Reviewer";
        vm.Prompt = "List risks.";
        vm.EditorTarget = vm.Targets[0];
        await vm.SaveAsync();
        cloud.Response.SetResult(new(Failure.None, "First result"));
        await Approve(vm, "Synthetic project");
        var first = Assert.Single(vm.Results);
        Assert.Equal("List risks.", cloud.Submitted!.Prompt);
        vm.ClearComparison();
        vm.Edit(false, false);
        vm.Prompt = "List next steps.";
        await vm.SaveAsync();
        cloud.Response = new(TaskCreationOptions.RunContinuationsAsynchronously);
        cloud.Response.SetResult(new(Failure.None, "Updated result"));
        await Approve(vm, "Synthetic project");
        Assert.Equal("List next steps.", cloud.Submitted!.Prompt);
        vm.ClearComparison();
        await vm.UpdateProfileAsync(true);
        var offline = Create();
        await offline.InitializeAsync();
        Assert.DoesNotContain(offline.Choices, c => c.Agent != null);
        Assert.Equal([1, 2], offline.Results.Select(e => e.AgentVersion).Order());
        await offline.OpenAsync(offline.Results.Single(e => e.Id == first.Id));
        Assert.Equal("First result", offline.SavedText);
        Assert.Equal(2, cloud.Submissions);
    }

    [Fact]
    public async Task C_PrivacyChangeExplainsRevocationAndBlocksNewRequests()
    {
        new SqlitePreferences(root).Open();
        var vm = Create();
        await vm.InitializeAsync();
        vm.Navigate(true);
        await vm.ConnectAsync(Key, false);
        var running = Approve(vm, "First synthetic request");
        await cloud.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Until(() => vm.Idle);
        var queued = Approve(vm, "Second synthetic request");
        await Until(() => vm.Idle && vm.ActiveCount == 2);
        vm.Navigate(false);
        await vm.TogglePrivacyAsync();
        await queued;
        cloud.Response.SetResult(new(Failure.None, "Discard"));
        await running;
        Assert.Contains("bill", vm.LocalMessage);
        Assert.Contains("Ollama", vm.LocalMessage);
        Assert.True(vm.LocalOnly);
        await vm.ConnectAsync(Key, false);
        Assert.Equal(1, cloud.Checks);
        Assert.Equal(1, cloud.Submissions);
        Assert.Empty(vm.Results);
        Assert.Equal(2, vm.History.Count);
        Assert.All(vm.History, item => Assert.Equal(Stage.Cancelled, item.Stage));
    }

    [Fact]
    public async Task D_ReconcileAndViewPreviousOutputWithoutReplay()
    {
        var prefs = new SqlitePreferences(root);
        prefs.Open();
        var vm = Create();
        await vm.InitializeAsync();
        await vm.ConnectAsync(Key, false);
        cloud.Response.SetResult(new(Failure.None, "Earlier result"));
        await Approve(vm, "Earlier synthetic input");
        var store = new WritingStore(root);
        var id = Guid.NewGuid();
        store.Begin(id, Guid.NewGuid(), store.Current()!);
        store.Move(id, Stage.Queued, Stage.Running, Failure.None, null);
        prefs.Open();
        var offline = Create();
        await offline.InitializeAsync();
        var interrupted = offline.History.Single(t => t.Id == id);
        Assert.Equal(Stage.Interrupted, interrupted.Stage);
        Assert.Contains("Review again", interrupted.Status);
        await offline.OpenAsync(Assert.Single(offline.Results));
        Assert.Equal("Earlier result", offline.SavedText);
        Assert.Equal(1, cloud.Submissions);
        Assert.Equal(1, cloud.Checks);
    }

    [Fact]
    public Task E_WritingComparisonClearsOnNavigation() => OnDispatcher(async () =>
    {
        var appearance = new Appearance(new SqlitePreferences(root));
        var theme = await appearance.LoadAsync();
        var vm = Create();
        await vm.InitializeAsync();
        var shell = new MainWindow(new ShellViewModel(appearance, theme, vm));
        shell.Show();
        try
        {
            await vm.ConnectAsync(Key, false);
            shell.MyAgents.IsSelected = true;
            shell.UpdateLayout();
            CandidateAccessibilityTests.Visuals<Button>(shell).First(b => b.Content as string == "New task")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(shell.TaskPanel.IsVisible);
            cloud.Response.SetResult(new(Failure.None, "Synthetic rewrite"));
            await Approve(vm, "Synthetic original");
            shell.UpdateLayout();
            var panels = CandidateAccessibilityTests.Visuals<TextBox>(shell).Where(t => t.IsReadOnly).ToArray();
            Assert.Equal(2, panels.Length);
            Assert.True(panels[0].Text == "Synthetic original" && panels[1].Text == "Synthetic rewrite");
            Assert.True(panels[0].TranslatePoint(new Point(panels[0].ActualWidth, 0), shell).X <= panels[1].TranslatePoint(new Point(), shell).X);
            shell.Results.IsSelected = true;
            Assert.Empty(vm.Original);
            Assert.Empty(vm.Output);
        }
        finally { shell.EndSession(); shell.Close(); }
        var offline = Create();
        await offline.InitializeAsync();
        await offline.OpenAsync(Assert.Single(offline.Results));
        Assert.Empty(offline.Original);
        Assert.True(offline.SavedText == "Synthetic rewrite");
        Assert.Equal(1, cloud.Submissions);
    });
}
