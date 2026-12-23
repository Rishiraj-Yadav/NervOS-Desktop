using System.Windows;
using NervOS.Application.Engine;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    public IReadOnlyList<LocalListing> NearbyApps { get; private set; } = [];
    public string DiscoveryNotice { get; private set; } = "";
    private LocalListing? chosen;
    private void ClearListings()
    {
        NearbyApps = [];
        chosen = null;
        NetworkConsent = false;
        DiscoveryNotice = AppAddress = "";
    }

    public void FindApps()
    {
        if (RemoteMode || !EnterAddress || !AppIdle || ChangingPrivacy) return;
        if (chosen?.Paste == AppAddress) AppAddress = "";
        chosen = null;
        NearbyApps = LocalDiscovery.Refresh(registrations, LocalOnly);
        DiscoveryNotice = NearbyApps.Count switch
        {
            0 => "No compatible apps listed. Start an app with sharing enabled or paste its NervOS v1 address below.",
            1 => "1 unverified listing. Check its identity against your app before testing.",
            _ => $"{NearbyApps.Count} unverified listings. Check the identity against your app before testing."
        };
        Refresh();
    }

    public bool ChooseListing(LocalListing listing)
    {
        if (RemoteMode || !EnterAddress || !AppIdle || ChangingPrivacy || !NearbyApps.Any(a => ReferenceEquals(a, listing))) return false;
        chosen = listing;
        AppAddress = listing.Paste;
        AppMessage = "";
        DiscoveryNotice = "Address filled in. Compare the full address with your app before testing.";
        NearbyApps = [];
        Refresh();
        return true;
    }

    private CompanionReview? appReview;
    private Guid? appSession;
    private int appGeneration;
    private string appInput = "";
    private bool remoteMode;
    private string appAddress = "";
    public bool RemoteMode
    {
        get => remoteMode;
        set
        {
            if (value == remoteMode || !AppIdle || !EnterAddress) return;
            remoteMode = value;
            ClearListings();
            NetworkConsent = false;
            AppMessage = "";
            Refresh();
        }
    }
    public bool LocalMode => !RemoteMode;
    private bool networkConsent;
    public bool NetworkConsent
    {
        get => networkConsent;
        set
        {
            networkConsent = value;
            if (!value) return;
            AppMessage = "";
            PropertyChanged?.Invoke(this, new(nameof(AppMessage)));
        }
    }
    public string AppAddress
    {
        get => appAddress;
        set
        {
            if (value == appAddress) return;
            appAddress = value;
            NetworkConsent = false;
            PropertyChanged?.Invoke(this, new(nameof(NetworkConsent)));
            PropertyChanged?.Invoke(this, new(nameof(NetworkNotice)));
        }
    }
    public string NetworkNotice => CompanionAddress.ParseRemote(AppAddress.Trim()) is { } target
        ? $"Test {target.RemoteHost}:443 over TLS. This reveals your IP address to the operator. No task text or pairing secret is sent."
        : "Use a public IPv4 address on port 443 with the full certificate fingerprint. Testing reveals your IP address.";
    public string TestLabel => RemoteMode ? "Test remote connection" : "Test connection";
    public string PairHint => RemoteMode
        ? "Enter the 64-character one-time secret from the operator within two minutes. Never enter a model API key."
        : "Enter the 8-digit code shown in the other app within two minutes.";
    public int CodeLimit => RemoteMode ? 64 : 8;
    public string PairLabel => RemoteMode ? "Allow access for 10 minutes" : "Pair for this session";
    public string DisconnectLabel => RemoteMode ? Pairing ? "Cancel pairing" : "Revoke access" : "Disconnect";
    public string AppWarning => RemoteMode
        ? "Your approved text leaves this PC. The operator controls processing, retention and charges outside NervOS limits. Revoking access cannot recall sent text or guarantee the task stops."
        : "The app may keep your text, use the internet or charge you separately. Disconnecting does not guarantee that a sent task stops.";
    public string ExpiryNotice => session.Companion.RemoteExpiry is { } expiry
        ? $"Access ends at {expiry.ToLocalTime():T}. Revoke access at any time." : "";
    public string AppMessage { get; private set; } = "";
    public bool AppBusy { get; private set; }
    public bool AppIdle => !AppBusy && !LocalOnly && !ChangingPrivacy;
    public bool AppPaired => session.Companion.Paired != null;
    public bool Pairing => session.Companion.Candidate != null;
    public bool EnterAddress => !AppPaired && !Pairing && !LocalOnly;
    public bool CanDisconnectApp => AppBusy || AppPaired || Pairing;
    public bool AppOffline => session.Companion.Offline != null;
    public bool CanCancelApp => session.Companion.CancellableTask != null && !session.Companion.Cancelling;
    public string CancelAppLabel => session.Companion.Cancelling ? "Cancellation requested" : "Cancel task";
    public string AppScope => (session.Companion.Paired ?? session.Companion.Candidate)?.SupportsCancel == true
        ? "Send text  ·  Read progress  ·  Request cancellation  ·  Save results"
        : "Send text  ·  Read progress  ·  Save results  ·  No cancellation";
    public string CancelAppHint => session.Companion.Paired?.SupportsCancel == true
        ? "Available after the app accepts the task. Wait for confirmation." : "This app cannot cancel a task.";
    public string OfflineNotice => session.Companion.Offline is { } app
        ? app.Address.Remote ? $"{app.Name} is offline or access ended. Test the remote address and pair again with a new secret." :
        $"{app.Name} is offline. Restart the app, then refresh or paste its new address. Your saved results are still available." : "";

    public void CheckAppConnection()
    {
        if (!session.Companion.CheckOffline()) return;
        DiscardAppReview();
        appInput = AppAddress = "";
        AppMessage = RemoteMode ? "Remote session ended. Review the other service before retrying a sent task." : "";
        AppResult = null;
        Refresh();
    }

    public async Task RequestAppCancelAsync(Guid? expected = null)
    {
        if (session.Companion.CancellableTask is not Guid id || (expected != null && id != expected)) return;
        var request = session.Companion.CancelAsync(id);
        if (session.Companion.Cancelling) AppMessage = "Cancellation requested. Waiting for the app to confirm…";
        Refresh();
        await request;
        await Reload();
    }

    public bool AppRunning => session.Companion.Running;
    public string AppName => (session.Companion.Paired ?? session.Companion.Candidate)?.Name ?? "";
    public string AppIdentity => (session.Companion.Paired ?? session.Companion.Candidate) is { } app ?
        app.Address.Remote ? $"Remote · {app.Address.RemoteHost}:443 · Certificate SHA-256\n{app.Address.Fingerprint}" :
        $"This PC · Port {app.Address.Port} · Identity ending {app.Address.Fingerprint[^12..]}" : "";
    public int AppPercent { get; private set; }
    public bool AppReviewing => appReview != null;
    public bool AppConsent { get; set; }
    public string ReviewedAppText => appReview?.Text ?? "";
    public bool AppEditing => !AppReviewing && AppPaired && !AppBusy;
    public Guid? AppResult { get; private set; }
    public bool HasAppResult => AppResult is Guid id && Results.Any(e => e.Id == id);
    public string AppInput
    {
        get => appInput;
        set
        {
            if (appInput == value || !AppEditing) return;
            appInput = value;
            AppMessage = "";
            PropertyChanged?.Invoke(this, new(nameof(AppMessage)));
        }
    }

    public void DiscardAppReview()
    {
        session.Companion.Discard();
        appReview = null;
        AppConsent = false;
    }

    public void EditAppText() { NetworkConsent = false; DiscardAppReview(); Refresh(); }

    public async Task TestAppAsync()
    {
        if (!AppIdle || !EnterAddress) return;
        var address = AppAddress.Trim();
        if (RemoteMode && (!NetworkConsent || CompanionAddress.ParseRemote(address) == null))
        {
            AppMessage = "Check the remote address and approve the network test. Ask the operator for a NervOS TLS address.";
            Refresh();
            return;
        }
        if (!RemoteMode && CompanionAddress.Parse(address) == null)
        {
            AppMessage = "This address isn’t supported. Use a NervOS v1 pairing address. For Ollama or MCP, use the links below.";
            Refresh();
            return;
        }
        // Never carry unsent input or approval over to another channel.
        DiscardAppReview();
        appInput = "";
        AppResult = null;
        NearbyApps = [];
        DiscoveryNotice = "";
        var generation = ++appGeneration;
        AppBusy = true;
        AppMessage = "Checking the app and its identity…";
        Refresh();
        var approved = NetworkConsent;
        NetworkConsent = false;
        var ok = RemoteMode ? await session.Companion.TestRemoteAsync(address, approved) :
            await session.Companion.TestAsync(address);
        AppBusy = false;
        if (generation == appGeneration)
        {
            if (ok && chosen is { } listed && listed.Paste == address && session.Companion.Candidate?.Name != listed.Name)
            {
                session.Companion.Disconnect();
                ClearListings();
                AppMessage = "The app name changed. Check the other app and copy its address directly.";
                Refresh();
                return;
            }
            appSession = session.Companion.Candidate?.Session;
            AppMessage = RemoteMode ? ok
                ? "Certificate matched. Compare the full fingerprint with the operator’s trusted record before pairing."
                : "Cannot verify the remote agent. Check its address, certificate and availability with the operator." :
                ok ? "Check the name below and get the code from the same app." :
                "Could not verify the app. Check that it is running and supports NervOS v1, then copy a fresh address.";
        }
        Refresh();
    }

    public async Task PairAppAsync(string code)
    {
        if (!AppIdle || appSession is not Guid id || !Pairing) return;
        var generation = appGeneration;
        AppBusy = true;
        AppMessage = "Pairing…";
        Refresh();
        var pairing = session.Companion.PairAsync(id, code);
        code = "";
        var ok = await pairing;
        if (generation == appGeneration)
            AppMessage = RemoteMode ? ok ? "Connected. Review each task before sending." :
                "Access denied or expired. Test again and get a new one-time secret." :
                ok ? "Paired for this session. Enter a task below." : "Pairing failed or expired. Test the connection again for a new code.";
        try { await Reload(); }
        finally { AppBusy = false; Refresh(); }
    }

    public void ReviewApp()
    {
        if (!AppEditing) return;
        AppResult = null;
        AppConsent = false;
        appReview = session.Companion.Prepare(appInput);
        AppMessage = appReview == null ? "Enter 1 to 4,000 characters of plain text without hidden formatting." : "";
        Refresh();
    }

    public async Task SendAppAsync()
    {
        if (!AppIdle || !AppConsent || appReview is not { } review) return;
        appReview = null;
        AppConsent = false;
        AppBusy = true;
        AppPercent = 0;
        AppMessage = "Checking the paired app…";
        var generation = ++appGeneration;
        var report = new Progress<int>(async percent =>
        {
            if (generation != appGeneration || !AppBusy) return;
            AppPercent = Math.Max(0, percent);
            AppMessage = percent < 0 ? "Sent once. Waiting for confirmation…" : percent == 0 ? "Accepted by the other app." : $"Running in the other app · {percent}%";
            if (session.Companion.Cancelling) AppMessage = "Cancellation requested. Waiting for the app to confirm…";
            if (percent <= 0) await Reload();
            else Refresh();
        });
        var sending = session.Companion.SendAsync(review, appInput, true, report);
        Refresh();
        var reply = await sending;
        AppBusy = false;
        appInput = (reply.Failure is Failure.QueueFull or Failure.Stale) && AppPaired ? review.Text : "";
        AppMessage = reply.Failure switch
        {
            Failure.None => "Done. Your result is saved on this PC.",
            Failure.Uncertain => "Outcome unknown. Check the other app before submitting anything again. NervOS will not retry.",
            Failure.Cancelled => "Cancelled. The app confirmed that it stopped this task.",
            Failure.Refused => "The app reported a failure. Check the other app for details.",
            Failure.Storage => "Could not save task data. Check storage and the other app before trying again.",
            Failure.QueueFull => "Wait for active tasks to finish, then review again.",
            Failure.Stale => "Review expired. Review the task again.",
            _ => "Connection lost or identity changed. No text was sent. Test the address again."
        };
        if (reply.Failure == Failure.None) AppResult = reply.TaskId;
        await Reload();
        if (AppResult is Guid saved) ResultReady?.Invoke(saved);
    }

    public void DisconnectCompanion()
    {
        appGeneration++;
        session.Companion.Disconnect();
        DiscardAppReview();
        ClearListings();
        appSession = AppResult = null;
        AppAddress = appInput = "";
        AppMessage = RemoteMode ? "Remote access ended. Saved results remain on this PC." :
            "Disconnected. Saved results remain on this PC.";
        Refresh();
    }
}

public partial class MainWindow
{
    private void ClearHiddenCode(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is false) PairCode.Clear();
    }

    private void FindApps(object sender, RoutedEventArgs e) => Writing.FindApps();

    private void ChooseListing(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: LocalListing listing } && Writing.ChooseListing(listing))
        {
            PairAddress.Focus();
            PairAddress.BringIntoView();
        }
    }

    private void OpenCompanion(object sender, RoutedEventArgs e)
    {
        SwitchPanel(CompanionPanel);
        if (Writing.EnterAddress) PairAddress.Focus();
        else if (Writing.AppEditing) AppText.Focus();
    }

    private async void TestApp(object sender, RoutedEventArgs e)
    {
        PairCode.Clear();
        await Writing.TestAppAsync();
        if (PairCode.IsVisible && CompanionPanel.IsVisible) PairCode.Focus();
    }

    private async void PairApp(object sender, RoutedEventArgs e)
    {
        var code = PairCode.Password;
        PairCode.Clear();
        var pairing = Writing.PairAppAsync(code);
        code = "";
        await pairing;
        if (AppText.IsVisible) AppText.Focus();
    }

    private void DisconnectApp(object sender, RoutedEventArgs e)
    {
        if (!Writing.AppBusy && Writing.AppInput.Length > 0 && !Writing.AppRunning && !Confirm("Disconnect and clear the unsent text for this app?")) return;
        if (Writing.AppRunning && !Confirm("Disconnect now? The app may keep working. NervOS will stop listening and may lose the result.")) return;
        PairCode.Clear();
        Writing.DisconnectCompanion();
        OpenCompanion(sender, e);
    }

    private void ReviewApp(object sender, RoutedEventArgs e)
    {
        Writing.ReviewApp();
        if (Writing.AppReviewing) AppApproval.Focus();
    }

    private void EditApp(object sender, RoutedEventArgs e) { Writing.EditAppText(); AppText.Focus(); }
    private async void CancelApp(object sender, RoutedEventArgs e) => await Writing.RequestAppCancelAsync();
    private async void SendApp(object sender, RoutedEventArgs e)
    {
        await Writing.SendAppAsync();
        if (CompanionPanel.IsVisible) Page.ScrollToTop();
    }
    private async void OpenAppResult(object sender, RoutedEventArgs e)
    {
        if (Writing.AppResult is Guid id) await ActivateResultAsync(id);
    }
}
