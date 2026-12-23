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

    private void ThemeTray()
    {
        if (menu == null) return;
        System.Drawing.Color Color(string key)
        {
            var color = ((System.Windows.Media.SolidColorBrush)Resources[key]).Color;
            return System.Drawing.Color.FromArgb(color.R, color.G, color.B);
        }
        menu.BackColor = Color("Surface");
        menu.ForeColor = Color("Ink");
        menu.ShowImageMargin = false;
        menu.Renderer = new TrayRenderer(Color("Tint"));
    }

    private sealed class TrayRenderer(System.Drawing.Color selected) : Forms.ToolStripProfessionalRenderer
    {
        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            using var fill = new System.Drawing.SolidBrush(e.Item.Selected ? selected : e.Item.BackColor);
            e.Graphics.FillRectangle(fill, new System.Drawing.Rectangle(System.Drawing.Point.Empty, e.Item.Size));
        }
    }

    internal void AttachTray()
    {
        menu = new Forms.ContextMenuStrip();
        ThemeTray();
        menu.Items.Add("Open NervOS", null, (_, _) => Restore());
        menu.Items.Add("Cancel all native tasks", null, (_, _) => RequestCancelAll());
        menu.Items.Add("Quit NervOS", null, (_, _) => RequestQuit());
        using var stream = System.Windows.Application.GetResourceStream(new Uri("/NervOS;component/NervOS.ico", UriKind.Relative)).Stream;
        var mark = new System.Drawing.Icon(stream);
        tray = new Forms.NotifyIcon
        {
            Icon = mark,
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
            mark.Dispose();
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
        menu.Items[1].Enabled = Writing.NativeSending;
        if (Writing.Options.MuteNotifications) notice?.Close();
    }

    private void PowerChanged(object sender, PowerModeChangedEventArgs args)
    {
        if (args.Mode == PowerModes.Suspend)
            Dispatcher.InvokeAsync(async () => { PairCode.Clear(); await Writing.SuspendAsync(); });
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
        button.Style = (Style)Resources[typeof(Button)];
        button.Resources = Resources;
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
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

    private int activationVersion;
    private Guid? pendingResult;
    private void ResumeActivation()
    {
        if (pendingResult is not Guid id || Writing.Busy || quitting) return;
        pendingResult = null;
        Dispatcher.InvokeAsync(async () => { if (!quitting && IsVisible) await ActivateResultAsync(id); });
    }

    internal async Task ActivateResultAsync(Guid id)
    {
        Restore();
        var version = ++activationVersion;
        pendingResult = null;
        await Writing.Reload();
        if (version != activationVersion || quitting) return;
        if (Writing.Busy) { pendingResult = id; return; }
        var entry = Writing.Results.FirstOrDefault(e => e.Id == id);
        if (entry != null && Writing.Idle)
        {
            ResetResults(this, new());
            Results.IsSelected = true;
            version = activationVersion;
            await Writing.OpenAsync(entry);
            if (version != activationVersion || !Results.IsSelected || Writing.Opened?.Id == id) return;
        }
        Activity.IsSelected = true;
        Writing.ShowFallback();
    }

    internal async void RequestCancelAll()
    {
        if (!Writing.NativeSending) return;
        Restore();
        if (Confirm("Cancel all native tasks? Use the connection page to request cancellation from supported apps. A provider may still process or bill a request."))
            await Writing.CancelAsync();
    }

    private async void HideInTray()
    {
        ApiKey.Clear();
        PairCode.Clear();
        if (Writing.AppReviewing) Writing.EditAppText();
        Writing.ClearMail(true);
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
            if (!confirm($"{count} active task(s). Quitting disconnects external apps. A provider may still process or bill a sent request.\n\nYes — Disconnect, cancel native tasks and quit\nNo — Stay in tray"))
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
