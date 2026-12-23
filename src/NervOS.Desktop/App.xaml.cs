using System.IO;
using System.Windows;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Application.Settings;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure;
using NervOS.Infrastructure.Documents;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Providers;
using NervOS.Infrastructure.Security;

namespace NervOS.Desktop;

public partial class App : System.Windows.Application
{
    private EventWaitHandle? activation;
    private RegisteredWaitHandle? listener;
    private GmailClient? gmail;
    private CloudClient? cloud;
    private McpClient? mcp;
    private OllamaClient? ollama;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Tests can select only a fresh GUID namespace under the temporary directory.
        var isolated = Guid.TryParseExact(Environment.GetEnvironmentVariable("NERVOS_TEST_ID"), "N", out var id);
        var root = isolated ? Path.Combine(Path.GetTempPath(), $"NervOS-{id:N}")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NervOS");

        try
        {
            activation = new EventWaitHandle(false, EventResetMode.AutoReset, $"NervOS.Desktop.{id:N}",
                new NamedWaitHandleOptions { CurrentUserOnly = true, CurrentSessionOnly = false }, out var owner);
            if (!owner)
            {
                activation.Set();
                Shutdown(0);
                return;
            }

            var appearance = new Appearance(new SqlitePreferences(root));
            var theme = await appearance.LoadAsync();
            cloud = new CloudClient();
            ollama = new OllamaClient();
            mcp = new McpClient();
            gmail = isolated ? null : GmailClient.Create(root);
            var documents = new LocalDocuments(isolated ? root : null);
            var startup = new SignInShortcut(isolated ? Path.Combine(root, "Startup") :
                Environment.GetFolderPath(Environment.SpecialFolder.Startup), Environment.ProcessPath!);
            var writing = new WritingViewModel(new AgentEngine(new WritingStore(root),
                new WindowsCredentials(root), cloud, ollama, documents, organizer: documents, mcp: mcp, onBattery: () => WindowsMonitor.OnBattery() == true,
                gaming: WindowsMonitor.FullScreenGame, companion: new CompanionClient(), gmail: gmail), startup, isolated ? null : new LocalRegistrations(), documents);
            await writing.InitializeAsync();
            var window = new MainWindow(new ShellViewModel(appearance, theme, writing), new WindowsMonitor());
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
            window.AttachTray();
            listener = ThreadPool.RegisterWaitForSingleObject(activation, (_, _) =>
                Dispatcher.InvokeAsync(window.Restore), null, Timeout.Infinite, false);
        }
        catch (Exception ex) when (ex is PreferencesUnavailableException or UnauthorizedAccessException
            or IOException or WaitHandleCannotBeOpenedException or StorageException)
        {
            MessageBox.Show("NervOS could not open your settings. Check folder access and free space, then reopen with the latest compatible version. Keep your database and backups for recovery.",
                "NervOS startup stopped", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown(1);
        }
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        if (MainWindow is MainWindow window) window.EndSession();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        listener?.Unregister(null);
        activation?.Dispose();
        cloud?.Dispose();
        ollama?.Dispose();
        gmail?.Dispose();
        mcp?.Dispose();
        base.OnExit(e);
    }
}
