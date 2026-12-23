using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Microsoft.Data.Sqlite;
using NervOS.Application.Ports;
using NervOS.Core.Writing;
using NervOS.Infrastructure.Persistence;
using Xunit;

namespace NervOS.IntegrationTests;

[Collection("Windows lifecycle")]
public sealed class ShellStartupTests : IDisposable
{
    private readonly string id = Guid.NewGuid().ToString("N");
    private string Root => Path.Combine(Path.GetTempPath(), $"NervOS-{id}");
    private readonly List<Process> processes = [];

    private Process Launch()
    {
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "NervOS.exe"))
        {
            UseShellExecute = false
        };
        start.Environment["NERVOS_TEST_ID"] = id;
        var process = Process.Start(start)!;
        processes.Add(process);
        return process;
    }

    private static async Task Until(Func<bool> ready)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!ready()) await Task.Delay(100, timeout.Token);
    }

    private async Task<Process> Open()
    {
        var process = Launch();
        await Until(() =>
        {
            process.Refresh();
            Assert.False(process.HasExited);
            return process.MainWindowTitle == "NervOS";
        });
        return process;
    }

    private static async Task SelectTab(AutomationElement window, string name)
    {
        var condition = new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem),
            new PropertyCondition(AutomationElement.NameProperty, name));
        AutomationElement? tab = null;
        await Until(() => (tab = window.FindFirst(TreeScope.Descendants, condition)) != null);
        ((SelectionItemPattern)tab!.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
    }

    private static async Task Close(Process process)
    {
        var window = AutomationElement.FromHandle(process.MainWindowHandle);
        AutomationElement? Find(string name) => window.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.NameProperty, name));
        await SelectTab(window, "Settings");
        AutomationElement? quit = null;
        await Until(() => (quit = Find("Quit NervOS"))?.Current.IsEnabled == true);
        ((InvokePattern)quit!.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(0, process.ExitCode);
    }

    [Fact]
    public async Task FutureSchemaStopsStartupAndLeavesDatabaseIntact()
    {
        new SqlitePreferences(Root).Open();
        var path = Path.Combine(Root, "Data", "nervos.db");
        var builder = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
        using (var db = new SqliteConnection(builder.ToString()))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "INSERT INTO __EFMigrationsHistory VALUES ('999999_Future','99.0')";
            command.ExecuteNonQuery();
        }

        var original = File.ReadAllBytes(path);
        var shell = Launch();
        await Until(() =>
        {
            shell.Refresh();
            return shell.MainWindowTitle == "NervOS startup stopped";
        });
        Assert.True(shell.CloseMainWindow());
        await shell.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(1, shell.ExitCode);
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public void NetworkClientReferencesStayInInfrastructure()
    {
        foreach (var name in new[] { "NervOS", "NervOS.Application", "NervOS.Core" })
        {
            using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, name + ".dll"));
            using var assembly = new PEReader(stream);
            var metadata = assembly.GetMetadataReader();
            var references = metadata.AssemblyReferences.Select(r => metadata.GetString(metadata.GetAssemblyReference(r).Name));
            Assert.DoesNotContain(references, r => r.StartsWith("System.Net.", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task ResultsExposeAccessibleActionsAndReopenWithNoConnection()
    {
        new SqlitePreferences(Root).Open();
        var store = new WritingStore(Root);
        var id = Guid.NewGuid();
        var connection = new Connection(Guid.NewGuid(), Destination.Supported[2], false);
        store.Begin(id, Guid.NewGuid(), connection);
        store.Move(id, Stage.Queued, Stage.Running, Failure.None, null);
        store.Move(id, Stage.Running, Stage.Completed, Failure.None, "Synthetic offline draft");
        Assert.Null(store.Current());
        var shell = await Open();
        var window = AutomationElement.FromHandle(shell.MainWindowHandle);
        AutomationElement? Find(string name) => window.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.NameProperty, name));
        await SelectTab(window, "Results");
        await Until(() => Find("Open rewrite") != null);
        ((InvokePattern)Find("Open rewrite")!.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        await Until(() => Find("Copy saved rewrite") != null);
        Assert.NotNull(Find("Export…"));
        var owner = shell.MainWindowHandle;
        Find("Export…")!.SetFocus();
        ((InvokePattern)Find("Export…")!.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        await Until(() => GetLastActivePopup(owner) != owner);
        Assert.True(PostMessage(GetLastActivePopup(owner), 0x10, 0, 0));
        await Until(() => GetLastActivePopup(owner) == owner);
        await Until(() => Find("Export…")?.Current.HasKeyboardFocus == true);
        Assert.True(Find("Export…")!.Current.IsEnabled);
        Assert.NotNull(Find("Delete result"));
        Assert.Null(Find("Original"));
        await Close(shell);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetLastActivePopup(IntPtr owner);

    [Fact]
    public async Task AgentControlsAndPersistedLocalOnlyBlockCloudButtons()
    {
        var shell = await Open();
        var window = AutomationElement.FromHandle(shell.MainWindowHandle);
        AutomationElement? Find(string name) => window.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.NameProperty, name));
        async Task Invoke(string name)
        {
            AutomationElement? button = null;
            await Until(() => (button = Find(name))?.Current.IsEnabled == true);
            ((InvokePattern)button!.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        }
        Task Select(string name) => SelectTab(window, name);
        await Select("My Agents");
        await Invoke("New task");
        await Until(() => Find("Choose file") != null);
        await Invoke("← My Agents");
        await Invoke("New agent");
        await Invoke("Save agent");
        await Until(() => Find("Enter a name of 1 to 80 characters.") != null);
        await Invoke("Cancel");
        await Select("Settings");
        await Invoke("Enable local-only mode");
        await Until(() => Find("Allow cloud connections") != null);
        Assert.False(Find("Test and connect")!.Current.IsEnabled);
        await Close(shell);
        shell = await Open();
        window = AutomationElement.FromHandle(shell.MainWindowHandle);
        await Select("Settings");
        await Until(() => Find("Allow cloud connections") != null);
        Assert.False(Find("Test and connect")!.Current.IsEnabled);
        Assert.True(Find("Check Ollama")!.Current.IsEnabled);
        await Close(shell);
    }

    [Fact]
    public async Task HiddenInstanceRestoresAndStartupShortcutIsOptInAndReversible()
    {
        var shell = await Open();
        var handle = shell.MainWindowHandle;
        var window = AutomationElement.FromHandle(handle);
        var shortcut = Path.Combine(Root, "Startup", "NervOS Desktop.lnk");
        Assert.False(File.Exists(shortcut));
        AutomationElement? Find(string name) => window.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.NameProperty, name));
        async Task Invoke(string name)
        {
            await Until(() => Find(name) != null);
            ((InvokePattern)Find(name)!.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        }
        await SelectTab(window, "Settings");
        await Invoke("Start at sign-in");
        await Until(() => File.Exists(shortcut));
        await Invoke("Disable start at sign-in");
        await Until(() => !File.Exists(shortcut));
        await Invoke("Disable notifications");
        await Until(() => Find("Enable notifications") != null);
        Assert.True(shell.CloseMainWindow());
        await Until(() => !IsWindowVisible(handle));
        var second = Launch();
        await second.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(0, second.ExitCode);
        await Until(() => IsWindowVisible(handle));
        var store = new WritingStore(Root);
        await Until(() => store.Options().TrayExplained);
        Assert.True(store.Options().MuteNotifications);
        await Close(shell);
    }

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr handle);

    [Fact]
    public async Task HardExitReconcilesDurableStagesOnlyOnceAcrossTwoRestarts()
    {
        var shell = await Open();
        var store = new WritingStore(Root);
        var connection = new Connection(Guid.NewGuid(), Destination.Supported[0], false);
        foreach (var stage in new[] { Stage.Queued, Stage.Running, Stage.Cancelling, Stage.Completed })
        {
            var id = Guid.NewGuid();
            store.Begin(id, Guid.NewGuid(), connection);
            if (stage != Stage.Queued) store.Move(id, Stage.Queued, Stage.Running, Failure.None, null);
            if (stage == Stage.Cancelling) store.Move(id, Stage.Running, stage, Failure.None, null);
            if (stage == Stage.Completed) store.Move(id, Stage.Running, stage, Failure.None, "Synthetic saved");
        }
        shell.Kill();
        await shell.WaitForExitAsync();
        for (int restart = 0; restart < 2; restart++)
        {
            shell = await Open();
            var history = store.History();
            Assert.Equal(4, history.Count);
            Assert.Equal("Synthetic saved", store.Result(Assert.Single(history, t => t.HasResult).Id));
            foreach (var task in history.Where(t => !t.HasResult))
            {
                Assert.Equal(Stage.Interrupted, task.Stage);
                var timeline = store.Events(task.Id);
                Assert.Single(timeline, e => e.Stage == Stage.Interrupted);
                Assert.Equal(Stage.Interrupted, timeline[^1].Stage);
                Assert.True(timeline.Count(e => e.Stage == Stage.Running) <= 1);
            }
            await Close(shell);
        }
    }

    [Fact]
    public async Task SecondLaunchRestoresMinimizedShell()
    {
        var first = await Open();
        var handle = first.MainWindowHandle;
        ShowWindowAsync(handle, 6);
        await Until(() => IsIconic(handle));
        var second = Launch();
        await second.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(0, second.ExitCode);
        await Until(() => !IsIconic(handle));
        await Close(first);
    }

    [Fact]
    public async Task KeyboardVisitsAllPagesAndThemeSurvivesRestart()
    {
        var process = await Open();
        var window = AutomationElement.FromHandle(process.MainWindowHandle);
        AutomationElement? Find(string name) => window.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.NameProperty, name));

        async Task Key(int code, string expected)
        {
            Assert.True(PostMessage(process.MainWindowHandle, 0x100, code, 1));
            Assert.True(PostMessage(process.MainWindowHandle, 0x101, code, 1));
            await Until(() => Find(expected) != null);
        }

        await Until(() => Find("Try a sample") != null);
        var database = Path.Combine(Root, "Data", "nervos.db");
        var beforeSample = File.ReadAllBytes(database);
        Find("Home")!.SetFocus();
        await Key(0x09, "Try a sample");
        await Key(0x20, "Sample notes");
        await Key(0x20, "Try a sample");
        Assert.Equal(beforeSample, File.ReadAllBytes(database));
        Assert.False(File.Exists(database + "-wal"));
        Find("Home")!.SetFocus();
        await Key(0x28, "New task");
        ((InvokePattern)Find("New task")!.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        await Until(() => Find("Review request") != null);
        Find("My Agents")!.SetFocus();
        await Key(0x28, "No task activity");
        await Key(0x28, "No saved results");
        await Key(0x28, "Search plugins");
        await Key(0x28, "Use dark theme");
        await Key(0x09, "Use dark theme");
        await Key(0x20, "Saved on this PC");
        Assert.NotNull(Find("Use light theme"));
        await Close(process);

        process = await Open();
        window = AutomationElement.FromHandle(process.MainWindowHandle);
        await SelectTab(window, "Settings");
        await Until(() => Find("Use light theme") != null);
        await Close(process);
    }

    public void Dispose()
    {
        foreach (var process in processes)
        {
            if (!process.HasExited)
            {
                process.Kill();
                process.WaitForExit();
            }
            process.Dispose();
        }
        if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
    }

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(IntPtr handle, int command);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr handle, uint message, int key, nint flags);
}
