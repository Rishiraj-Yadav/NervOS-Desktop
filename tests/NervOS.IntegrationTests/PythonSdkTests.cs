#if PYTHON_SDK
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NervOS.Application.Settings;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure;
using NervOS.Infrastructure.Persistence;
using Xunit;
using static NervOS.IntegrationTests.CandidateAccessibilityTests;

namespace NervOS.IntegrationTests;

public sealed partial class QueueTests
{
    // This test is explicitly enabled by the SDK developer. Desktop never starts Python.
    private static Process StartHelper(string? prefix)
    {
        var repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var python = prefix == null ? "artifacts/e4/venv/Scripts/python.exe" : "artifacts/e5/venv/Scripts/python.exe";
        var info = new ProcessStartInfo(Path.Combine(repo, python))
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
        };
        info.ArgumentList.Add("-I");
        if (prefix != null)
        {
            info.ArgumentList.Add("-c");
            info.ArgumentList.Add("import sys, runpy, functools, nervos_agent.agent as a; " +
                "a._register=functools.partial(a._register,prefix=sys.argv.pop(1)); " +
                "sys.argv=sys.argv[1:]; runpy.run_path(sys.argv[0],run_name='__main__')");
            info.ArgumentList.Add(prefix);
        }
        info.ArgumentList.Add(Path.Combine(repo, "sdk/python/examples/reading_helper.py"));
        if (prefix != null) info.ArgumentList.Add("--list");
        return Process.Start(info)!;
    }

    [Fact]
    public Task PythonSdkDesktopJourney() => PythonJourney(null);

#if LOCAL_ADAPTERS
    [Fact]
    public Task LocalDiscoveryDesktopJourney() => PythonJourney(@"Local\NervOS.Test." + Guid.NewGuid() + ".");
#endif

    private Task PythonJourney(string? prefix) => TrayJourneyTests.OnDispatcher(async () =>
    {
        var engine = Linked(new CompanionClient());
        var appearance = new Appearance(new SqlitePreferences(root));
        var source = prefix == null ? null : new LocalRegistrations(prefix);
        var vm = new WritingViewModel(engine, registrations: source);
        await vm.InitializeAsync();
        var shell = new ShellViewModel(appearance, await appearance.LoadAsync(), vm);
        var window = new MainWindow(shell) { Height = 860 };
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
            var dir = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, prefix == null ? "E4" : "E5"));
            using var file = File.Create(Path.Combine(dir.FullName, name + ".png"));
            encoder.Save(file);
        }

        async Task Pair(Process helper)
        {
            async Task<string> Line() => await helper.StandardOutput.ReadLineAsync().WaitAsync(Wait)
                ?? throw new InvalidOperationException("Example stopped. Check SDK installation.");
            await Line();
            await Line();
            var address = await Line();
            if (source == null) window.PairAddress.Text = address;
            else
            {
                Click(window.FindLocalApps);
                await Capture(window.Width < 750 ? "CompactListings" : "Listings");
                Assert.Single(vm.NearbyApps);
                Assert.False(vm.Pairing);
                Click(Visuals<Button>(window.CompanionPanel).Single(b => b.Content as string == "Use address"));
                Assert.Equal(address, window.PairAddress.Text);
                Assert.False(vm.AppPaired);
                await Capture(window.Width < 750 ? "CompactSelected" : "Selected");
            }
            Click(window.TestCompanion);
            await TrayJourneyTests.Until(() => !vm.AppBusy);
            Assert.True(vm.Pairing, vm.AppMessage);
            if (source != null) Assert.Empty(source.ReadSlots());
            Assert.True(engine.Companion.Candidate!.SupportsCancel);
            await Capture("Pair");
            window.PairCode.Password = (await Line()).Split(' ')[^1];
            Click(window.ConfirmApp);
            await TrayJourneyTests.Until(() => !vm.AppBusy);
            Assert.True(vm.AppPaired, vm.AppMessage);
            await TrayJourneyTests.Until(() => window.AppReviewButton.IsVisible && window.AppReviewButton.IsEnabled);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }

        async Task Send()
        {
            window.AppText.Text = "A short reading example. An example for a reader.";
            Click(window.AppReviewButton);
            Assert.False(window.AppSend.IsEnabled);
            await Capture("Review");
            window.AppApproval.IsChecked = true;
            Click(window.AppSend);
            await TrayJourneyTests.Until(() => !vm.AppBusy || vm.AppPercent >= 10);
            Assert.True(vm.CanCancelApp, vm.AppMessage);
        }

        var processes = new List<Process>();
        try
        {
            window.Show();
            window.MyAgents.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Click(window.ConnectAppLink);
            await Capture("Connect");
            if (source != null)
            {
                Click(window.FindLocalApps);
                await Capture("Empty");
                Assert.Empty(vm.NearbyApps);
                Click(window.ListingTools);
                Assert.True(window.ExternalPanel.IsVisible);
                Assert.False(vm.HasServer);
                Click(Visuals<Button>(window.ExternalPanel).Single(b => b.Content as string == "← My Agents"));
                Click(window.ConnectAppLink);
                Click(window.ListingModels);
                Assert.True(window.Settings.IsSelected);
                window.MyAgents.IsSelected = true;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                if (!window.CompanionPanel.IsVisible) Click(window.ConnectAppLink);
            }
            var first = StartHelper(prefix);
            processes.Add(first);
            await Pair(first);
            await Send();
            await Capture("Progress");
            var taskId = engine.Companion.CancellableTask!.Value;
            Assert.False(await engine.Companion.CancelAsync(Guid.NewGuid()));
            Click(window.AppCancel);
            await TrayJourneyTests.Until(() => !vm.AppBusy && vm.History.Any(e => e.Stage == Stage.Cancelled));
            Assert.False(await engine.Companion.CancelAsync(taskId));
            Assert.Empty(vm.Results);
            await Capture("Cancelled");
            shell.ChangeTheme.Execute(null);
            await TrayJourneyTests.Until(() => !shell.Busy);
            window.Width = 700;
            await Send();
            await TrayJourneyTests.Until(() => !vm.AppBusy && vm.HasAppResult);
            var result = Assert.Single(vm.Results);
            Assert.Contains("example (2)", engine.ReadResult(result.Id));
            await Capture("Saved");
            Click(Visuals<Button>(window.CompanionPanel).Single(b => b.Content as string == "Open saved result"));
            await TrayJourneyTests.Until(() => vm.Opened?.Id == result.Id);
            await Capture("ReadingGuide");
            window.MyAgents.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            first.Kill();
            await first.WaitForExitAsync().WaitAsync(Wait);
            await TrayJourneyTests.Until(() => vm.AppOffline);
            Assert.True(Assert.Single(vm.Managed(), r => r.Connected).Offline);
            Assert.Null(engine.Companion.Prepare("stale"));
            await Capture("Offline");
            var second = StartHelper(prefix);
            processes.Add(second);
            await Pair(second);
            var replacement = Assert.Single(vm.Managed(), r => r.Connected);
            Assert.NotEqual(result.InstanceKey, replacement.Id);
            Assert.Empty(replacement.Tasks);
            Assert.Equal(result.Id, Assert.Single(vm.Results).Id);
            Click(window.DisconnectCompanionButton);
            await second.WaitForExitAsync().WaitAsync(Wait);
            Assert.Equal(0, second.ExitCode);
            Assert.Equal(0, cloud.Submissions);
        }
        finally
        {
            engine.Companion.Disconnect();
            foreach (var process in processes)
            {
                if (!process.HasExited) process.Kill();
                process.Dispose();
            }
            window.EndSession();
            window.Close();
            await vm.Reload();
        }
    });
}
#endif
