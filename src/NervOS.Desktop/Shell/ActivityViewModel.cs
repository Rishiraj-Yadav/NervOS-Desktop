using NervOS.Application.Ports;
using NervOS.Core.Writing;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    private int draftVersion;
    private string agentFilter = "All agents";
    private string stageFilter = "All states";
    public IReadOnlyList<string> AgentFilters { get; private set; } = ["All agents"];
    public int AttentionCount => History.Count(e => e.Stage is Stage.Failed or Stage.Interrupted);
    public int CompletedToday => History.Count(FinishedToday);
    private static bool FinishedToday(Entry entry) => entry.Stage == Stage.Completed && entry.UpdatedUtc.ToLocalTime().Date == DateTime.Today;
    public IReadOnlyList<string> StageFilters { get; } = ["All states", "Active", "Needs attention", "Completed today", "Paused", .. Enum.GetNames<Stage>()];
    public string AgentFilter
    {
        get => agentFilter;
        set { if (value != null && value != agentFilter) { agentFilter = value; Refresh(); } }
    }
    public string StageFilter
    {
        get => stageFilter;
        set { if (value != null && value != stageFilter) { stageFilter = value; Refresh(); } }
    }
    public IEnumerable<Entry> Filtered => History.Where(e =>
        AgentMatches(e, agentFilter) &&
        (stageFilter switch
        {
            "All states" => true,
            "Active" => e.Active,
            "Completed today" => FinishedToday(e),
            "Paused" => e.Hold != null,
            "Needs attention" => e.Stage is Stage.Interrupted or Stage.Failed,
            _ => e.Stage.ToString() == stageFilter
        }));
    public bool NoMatches => !EmptyHistory && !Filtered.Any();
    public bool NativeSending => session.Tasks.ActiveCount > 0;
    public int ActiveCount => session.Tasks.ActiveCount + (session.Companion.Running ? 1 : 0);
    public bool Full => ActiveCount >= session.Tasks.Capacity;
    public string QueueSummary => AppRunning ? $"Connected app active · {Queued} native tasks waiting" : Full ? $"Queue full · {ActiveCount} of {session.Tasks.Capacity}. Wait or cancel a task in Activity." :
        $"{History.Count(e => e.Stage == Stage.Running)} running  ·  {History.Count(e => e.Stage == Stage.Queued)} queued  ·  " +
        $"{History.Count(e => e.Stage == Stage.Cancelling)} cancelling  ·  {session.Tasks.Capacity} maximum";
    public string NextPosition => Full ? QueueSummary : session.Registry.Resolve(Key(current), Target)?.HoldReason != null ? "Will wait while paused" :
        $"Eligible queue position {History.Count(e => e.Stage == Stage.Queued && e.Hold == null) + 1}";
    public Entry? Latest => Results.FirstOrDefault();
    public string RecentFailure => Issue is { } e
        ? $"Last issue · {e.AgentName} · {(e.Connected ? e.Status : Explain(e.Failure))}" : "";
    public string Timeline { get; private set; } = "";

    public void ShowFallback()
    {
        AgentFilter = AgentFilters[0];
        StageFilter = StageFilters[0];
        HistoryMessage = "Result unavailable. Check the task in Activity.";
        Refresh();
    }

    private int inspection;
    public Guid? Inspected { get; private set; }
    public void CloseTimeline()
    {
        inspection++;
        Inspected = null;
        Timeline = "";
        Refresh();
    }

    public async Task InspectAsync(Entry entry)
    {
        var version = ++inspection;
        try
        {
            var events = await Task.Run(() => session.Events(entry.Id));
            if (version != inspection) return;
            if (events.Count == 0) Timeline = "Task unavailable.";
            else
            {
                var elapsed = (entry.Active ? DateTime.UtcNow : events[^1].AtUtc) - events[0].AtUtc;
                Timeline = $"{entry.AgentName} · {elapsed.TotalSeconds:F1} seconds\n" +
                    string.Join("\n", events.Select(e => $"{e.AtUtc.ToLocalTime():G} · {e.Stage}")) +
                    (entry.Failure == Failure.None ? "" : "\n" + Explain(entry.Failure)) + (entry.Stage == Stage.Interrupted ? "\nThis request may have reached the provider. Check before running again." : "");
            }
        }
        catch (StorageException) { Timeline = Explain(Failure.Storage); }
        if (version != inspection) return;
        Inspected = entry.Id;
        Refresh();
    }

    public async Task CancelAsync(Guid? id = null)
    {
        if (id is Guid task && History.Any(e => e.Id == task && e.Connected))
        {
            await RequestAppCancelAsync(task);
            return;
        }
        HistoryMessage = "Cancellation requested. A sent request may still be processed or billed.";
        Refresh();
        await Task.Run(() => session.Tasks.Cancel(id));
        await Reload();
    }

    public void Again(Entry entry)
    {
        if (!Managing || HasDocument || Draft.Length != 0)
        {
            Message = "Finish or clear the current draft before starting another review.";
            Refresh();
            return;
        }
        var choice = Choices.FirstOrDefault(c => Key(c) == Key(entry));
        DiscardReview();
        if (choice != null)
        {
            concise = false;
            current = choice;
            if (BuiltIn) builtInTarget = Targets.FirstOrDefault(t => t == entry.Target);
        }
        Message = choice == null ? "Assistant removed. Choose an assistant and supply new input." :
            "Supply new input and review the current instructions and model before running again.";
        Refresh();
    }

    public DesktopOptions Options { get; private set; } = new();
    public string TrayAction => Options.QuitOnClose ? "Close to tray" : "Quit on window close";
    public string NotificationAction => Options.MuteNotifications ? "Enable notifications" : "Disable notifications";
    private bool startAtSignIn;
    public string SignInAction => startAtSignIn ? "Disable start at sign-in" : "Start at sign-in";
    public string LifecycleStatus { get; private set; } = "";
    public string LifecycleSummary => (Options.QuitOnClose ? "Closing quits NervOS" : "Closing keeps tasks running in the tray") +
        (Options.MuteNotifications ? " · Notifications off" : " · Notifications on") +
        (startAtSignIn ? " · Start at sign-in on" : " · Start at sign-in off");

    public async Task SetOptionAsync(string option)
    {
        await viewStateGate.WaitAsync();
        try
        {
            if (option == "Startup")
            {
                var changed = signIn != null && await Task.Run(() => signIn.TrySet(!startAtSignIn));
                if (changed) startAtSignIn = !startAtSignIn;
                LifecycleStatus = changed ? "Sign-in shortcut updated." : "Couldn’t change the sign-in shortcut. Check Windows permissions.";
                return;
            }
            var next = option switch
            {
                "Tray" => Options with { QuitOnClose = !Options.QuitOnClose },
                "Notifications" => Options with { MuteNotifications = !Options.MuteNotifications },
                "Explained" => Options with { TrayExplained = true },
                _ => throw new ArgumentOutOfRangeException(nameof(option))
            };
            await Task.Run(() => session.SetOptions(next));
            Options = next;
            LifecycleStatus = "Saved on this PC";
        }
        catch (StorageException) { LifecycleStatus = Explain(Failure.Storage); }
        finally { viewStateGate.Release(); Refresh(); }
    }

    public event Action<Guid>? ResultReady;
    public async Task SuspendAsync()
    {
        ClearMail(true);
        DiscardReview();
        check?.Cancel();
        ResetPlan();
        ToolText = ToolMessage = ToolOutput = CenterMessage = "";
        NetworkConsent = false;
        if (CanDisconnectApp) DisconnectCompanion();
        await Task.Run(session.Tasks.Suspend);
        await Reload();
    }
    public Task<bool> StopAsync(TimeSpan timeout)
    {
        check?.Cancel();
        return session.Tasks.StopAsync(timeout);
    }
}
