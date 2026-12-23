using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Application.Settings;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Security;
using Xunit;

namespace NervOS.IntegrationTests;

[Collection("Windows lifecycle")]
public sealed class TrayJourneyTests
{
    [Fact]
    public Task QueueHideActivateDeleteMuteAndQuit() => OnDispatcher(Journey);

    internal static async Task OnDispatcher(Func<Task> journey)
    {
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            dispatcher.InvokeAsync(async () =>
            {
                try { await journey(); finished.SetResult(); }
                catch (Exception e) { finished.SetException(e); }
                finally { dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }
            });
            Dispatcher.Run();
        })
        { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(35));
    }

    internal static async Task Until(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        while (!condition()) await Task.Delay(15, timeout.Token);
    }

    private static async Task Journey()
    {
        var root = Directory.CreateTempSubdirectory("NervOS-Tray-").FullName;
        var preferences = new SqlitePreferences(root);
        var appearance = new Appearance(preferences);
        var theme = await appearance.LoadAsync();
        var cloud = new ControlledCloud();
        var store = new WritingStore(root);
        var session = new AgentEngine(store, new WindowsCredentials(root), cloud);
        var vm = new WritingViewModel(session);
        await vm.InitializeAsync();
        await vm.ConnectAsync("synthetic", false);
        var shell = new MainWindow(new ShellViewModel(appearance, theme, vm));
        shell.Show();
        shell.AttachTray();
        Task Submit(string text)
        {
            vm.Draft = text;
            vm.Prepare();
            vm.Consent = true;
            Assert.True(vm.CanSubmit);
            return vm.SubmitAsync();
        }
        try
        {
            shell.MyAgents.IsSelected = true;
            var first = Submit("Synthetic one");
            await cloud.Started.Task.WaitAsync(TimeSpan.FromSeconds(8));
            await Until(() => vm.Idle);
            var waiting = Submit("Synthetic two");
            await Until(() => vm.Idle && vm.History.Any(e => e.Stage == Stage.Queued));
            shell.Close();
            Assert.False(shell.IsVisible);
            await Until(() => vm.Options.TrayExplained);
            await vm.CancelAsync(vm.History.Single(e => e.Stage == Stage.Queued).Id);
            await waiting;
            Assert.Equal(1, cloud.Submissions);
            cloud.Response.SetResult(new(Failure.None, "Synthetic result"));
            await first;
            var saved = Assert.Single(vm.Results);
            Assert.Equal("Synthetic result", store.Result(saved.Id));
            var button = Assert.IsType<Button>(shell.Notice!.Content);
            Assert.Equal("NervOS · Result saved. Open result", button.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Until(() => vm.Opened?.Id == saved.Id);
            Assert.True(shell.IsVisible);
            Assert.True(shell.Results.IsSelected);
            Assert.Equal("Synthetic result", vm.SavedText);
            await vm.DeleteAsync(saved, false, true);
            await shell.ActivateResultAsync(saved.Id);
            Assert.True(shell.Activity.IsSelected);
            Assert.Contains("unavailable", vm.HistoryMessage);

            await vm.SetOptionAsync("Notifications");
            shell.MyAgents.IsSelected = true;
            await Submit("Synthetic muted");
            Assert.Null(shell.Notice);
            var retained = Assert.Single(vm.Results);
            vm.ClearComparison();
            cloud.Response = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var active = Submit("Synthetic active");
            await Until(() => vm.Idle && cloud.Submissions == 3);
            await shell.QuitAsync(message =>
            {
                Assert.Contains("1 active", message);
                Assert.Contains("bill", message);
                return false;
            });
            Assert.False(shell.IsVisible);
            Assert.Equal(1, vm.ActiveCount);
            shell.Restore();
            var exit = shell.QuitAsync(_ => true);
            await Until(() => store.History().Any(e => e.Stage == Stage.Cancelling));
            cloud.Response.SetResult(new(Failure.None, "Late"));
            await Task.WhenAll(active, exit);
            Assert.False(shell.IsVisible);
            Assert.Equal(0, vm.ActiveCount);
            Assert.Equal("Synthetic result", store.Result(retained.Id));
            Assert.Single(store.History(), e => e.HasResult);
        }
        finally
        {
            await session.Tasks.StopAsync(TimeSpan.FromSeconds(1));
            if (shell.IsLoaded) { shell.EndSession(); shell.Close(); }
            Directory.Delete(root, true);
        }
    }
}

[CollectionDefinition("Windows lifecycle", DisableParallelization = true)]
public sealed class WindowsLifecycleCollection;
