using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace NervOS.Desktop.Shell;

public partial class MainWindow
{
    private Forms.NotifyIcon? tray;
    private Forms.ContextMenuStrip? menu;
    private bool quitting;
    private bool allowClose;
    private Window? notice;

    internal void AttachTray()
    {
        menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open NervOS", null, (_, _) => Restore());
        menu.Items.Add("Cancel all", null, (_, _) => RequestCancelAll());
        menu.Items.Add("Quit NervOS", null, (_, _) => RequestQuit());
        tray = new Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true
        };
        tray.DoubleClick += (_, _) => Restore();
        Writing.PropertyChanged += RefreshTray;
        Writing.ResultReady += NotifyResult;
        SystemEvents.PowerModeChanged += PowerChanged;
        RefreshTray(null, new(null));
        Closed += (_, _) =>
        {
            SystemEvents.PowerModeChanged -= PowerChanged;
            Writing.PropertyChanged -= RefreshTray;
            Writing.ResultReady -= NotifyResult;
            notice?.Close();
            tray.Dispose();
            menu.Dispose();
        };
    }

    private void RefreshTray(object? sender, PropertyChangedEventArgs args)
    {
        if (tray == null || menu == null) return;
        var count = Writing.ActiveCount;
        var text = $"NervOS · {count} active";
        if (tray.Text != text) tray.Text = text;
        menu.Items[0].Text = $"Open NervOS · {count} active";
        menu.Items[1].Enabled = count > 0;
        if (Writing.Options.MuteNotifications) notice?.Close();
    }

    private void PowerChanged(object sender, PowerModeChangedEventArgs args)
    {
        if (args.Mode == PowerModes.Suspend)
            Dispatcher.InvokeAsync(async () => await Writing.SuspendAsync());
    }

    internal Window? Notice => notice;
    private void NotifyResult(Guid id)
    {
        if (Writing.Options.MuteNotifications || quitting) return;
        ShowNotice("NervOS · Result saved. Open result", async () => await ActivateResultAsync(id));
    }

    // Each non-activating banner captures its own opaque task ID. No document metadata leaves the app.
    private void ShowNotice(string text, Action open)
    {
        notice?.Close();
        var button = new Button { Content = text, Padding = new Thickness(16), FontSize = 15 };
        var area = SystemParameters.WorkArea;
        var banner = new Window
        {
            Title = "NervOS notification",
            Content = button,
            Width = 384,
            Height = 72,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowActivated = false,
            ShowInTaskbar = false,
            Topmost = true,
            Left = area.Right - 400,
            Top = area.Bottom - 88
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        timer.Tick += (_, _) => banner.Close();
        banner.Closed += (_, _) => { timer.Stop(); notice = null; };
        button.Click += (_, _) => { banner.Close(); open(); };
        notice = banner;
        banner.Show();
        timer.Start();
    }

    internal async Task ActivateResultAsync(Guid id)
    {
        Restore();
        await Writing.Reload();
        var entry = Writing.Results.FirstOrDefault(e => e.Id == id);
        if (entry != null && Writing.Idle)
        {
            Results.IsSelected = true;
            await Writing.OpenAsync(entry);
            if (Writing.Opened?.Id == id) return;
        }
        Activity.IsSelected = true;
        Writing.ShowFallback();
    }

    internal async void RequestCancelAll()
    {
        if (Writing.ActiveCount == 0) return;
        Restore();
        if (Confirm($"Cancel all {Writing.ActiveCount} active tasks? A provider may still process or bill a request."))
            await Writing.CancelAsync();
    }

    private async void HideInTray()
    {
        ApiKey.Clear();
        Hide();
        if (Writing.Options.TrayExplained) return;
        if (!Writing.Options.MuteNotifications)
            ShowNotice("NervOS stays in the tray. Click to reopen.", Restore);
        await Writing.SetOptionAsync("Explained");
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (allowClose) return;
        e.Cancel = true;
        if (quitting) return;
        if (!Writing.Options.QuitOnClose && tray != null) HideInTray();
        else Dispatcher.InvokeAsync(RequestQuit);
    }

    internal async void RequestQuit() => await QuitAsync(Confirm);

    internal async Task QuitAsync(Func<string, bool> confirm)
    {
        if (quitting) return;
        if (model.Busy || Writing.Busy || Writing.ChangingPrivacy)
        {
            Restore();
            if (Writing.Checking) Writing.Cancel();
            MessageBox.Show(this, "Wait for the current settings or file operation to finish, then quit again.", "NervOS");
            return;
        }
        if (Writing.Unsaved && !confirm("Quit and discard unsaved results?")) return;
        var count = Writing.ActiveCount;
        if (count > 0)
        {
            Restore();
            if (!confirm($"{count} active task(s). A provider may still process or bill a sent request.\n\nYes — Cancel and quit\nNo — Stay in tray"))
            {
                HideInTray();
                return;
            }
        }
        quitting = true;
        IsEnabled = false;
        await Writing.StopAsync(TimeSpan.FromSeconds(5));
        allowClose = true;
        Close();
    }

    internal void EndSession()
    {
        quitting = allowClose = true;
        Writing.StopAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
    }
}
