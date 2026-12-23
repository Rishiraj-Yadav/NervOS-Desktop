using System.Globalization;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    private List<Usage> usage = [];
    private DateOnly usageDay;
    public Limits Policy => session.Limits();
    public bool BatteryHold => Policy.PauseOnBattery && session.Tasks.OnBattery;
    public string PowerNote => BatteryHold ? "Local model queue paused on battery. Plug in or change limits to resume." : "";
    public string QueueHoldNote => session.Registry.Resolve(Key(current), Target)?.HoldReason is string reason
        ? $"Queue paused · {reason}" : session.Tasks.GameHoldEnabled(Key(current)) ? "Gaming pause enabled for full-screen Direct3D games." : "";
    public bool Gaming => session.Tasks.Gaming;
    public bool NewDay => usageDay != DateOnly.FromDateTime(DateTime.Now);
    private static string Money(decimal n) => n is > 0 and < .000001m ? "<$0.000001" : "$" + n.ToString("0.00####");
    private static string Cap(decimal limit) => limit == 0 ? "No limit" : Money(limit);
    private static string Cost(Usage u) => u.UnknownCost == 0 ? Money(u.Usd) :
        u.UnknownCost == u.Calls ? "Unknown" : $"{Money(u.Usd)} + unknown";
    private static string Count(long count, int missing, int calls) => missing == 0 ? count.ToString("N0") :
        missing == calls ? "Unknown" : $"{count:N0} + unknown";
    private Usage Today => Usage.Sum(usage.Where(u => u.Day == usageDay));
    private Usage Month => Usage.Sum(usage);
    public string CallsToday => Today.Calls.ToString("N0");
    public string InputToday => Count(Today.Input, Today.MissingInput, Today.Calls);
    public string OutputToday => Count(Today.Output, Today.MissingOutput, Today.Calls);
    public string EstimateToday => Cost(Today);
    public string MonthLabel => $"{Cost(Month)}  /  {Cap(Policy.MonthlyUsd)}";
    public double MonthPercent => Policy.MonthlyUsd == 0 ? 0 : (double)Math.Min(100m, Month.Usd / Policy.MonthlyUsd * 100);
    public string DailyLabel => $"Daily budget  ·  {Cap(Policy.DailyUsd)}    /    Calls  ·  {(Policy.DailyCalls == 0 ? "No limit" : Policy.DailyCalls.ToString())}";
    public string UsageNote => Month.UnknownCost > 0 ?
        $"{Month.UnknownCost} cloud request(s) this month have unknown costs. A budget blocks new cloud requests while its period has missing costs." :
        "Estimates use your rates at dispatch. Local generation has no cloud fee. Provider billing is unavailable.";

    public sealed record AgentRow(AgentSnapshot Snapshot, Card? Card, Usage Today, string Daily)
    {
        public AgentRegistration Registration => Snapshot.Registration;
        public Entry[] Tasks => Snapshot.Tasks;
        public bool Approval => Snapshot.Approval;
        public bool Step => Snapshot.Step;
        public bool Connected => Registration.Identity.Connected;
        public bool Remote => Registration.Identity.Remote;
        public bool Native => !Connected;
        public bool Offline => Registration.Availability == Core.Agents.Readiness.Offline;
        public string DisconnectLabel => Offline ? "Forget connection" : "Disconnect";
        public string Access => Connected ? "Reviewed text only. This app controls its own tools. Disconnect to end access." : Organizer ? (Disabled ? "File moves are blocked" : "Ask before each move") :
            string.Join("\n", Snapshot.Permissions.Select(p => $"{p.Tool.Name}   ·   {p.Permission?.ToString() ?? "Unavailable"}"));
        public IEnumerable<string> Decisions => Snapshot.Decisions.Select(d =>
            $"{d.Time:t}   ·   {ToolRegistry.Find(d.ToolId)?.Name}   ·   {d.Outcome}");
        public string Id => Registration.Identity.Id;
        public bool Organizer => Registration.Identity.Organizer;
        public bool IsModel => !Organizer && Native;
        public bool HasOutputsSection => !Organizer;
        public bool CanChat => Registration.Unavailable(AgentAction.Chat) == null;
        public string ChatHint => Registration.Unavailable(AgentAction.Chat) ?? "Review each message before sending.";
        public string RunLabel => Offline ? "Reconnect" : Connected ? "Open connection" : Approval ? "Review request" : Step ? "Review step" :
            Card == null ? "Open organizer" : Card.Available ? "Run now" : Card.Action;
        public bool Installed => Registration.Identity.Profile?.Package != null;
        public bool Custom => Registration.Identity.Profile != null;
        public string Name => Registration.Identity.Name;
        public string Icon => Connected ? "\uE71B" : Card?.Icon ?? "\uE8B7";
        public string Kind => Registration.Identity.Kind;
        public string Type => Registration.Identity.Origin.ToString();
        public string SourceLabel => Registration.Identity.Profile?.Package is { } package ? $"Native · Package v{package.Version}" : Remote ? "Connected · Remote agent" : Connected ? "Connected · Local app" : $"{Type} · {Kind}";
        public string LastIssue => Latest is { Connected: true, Stage: Stage.Interrupted } ? "Outcome unknown" : Latest?.Stage is Stage.Failed or Stage.Interrupted ? $"Last task {Latest.Stage.ToString().ToLowerInvariant()}" : "";
        public string PauseNotice => State == "Paused" ? StateNote : "";
        public string Source => Registration.Identity.Profile?.Package is { } package ? $"Native  ·  Installed package  ·  {package.Source}\nPackage ID  ·  {package.Id}" : Remote ? "Remote · Text leaves this PC. The operator controls processing and billing." : Connected ? "Connected · Runs in another app on this PC" : $"{Type}   ·   {Kind}   ·   {(Organizer ? "Local file tool" : "NervOS engine")}   ·   v{Registration.Identity.Version}";
        public string Purpose => Connected ? Registration.Identity.SupportsCancel ?
            "Send reviewed text, follow progress and request cancellation." : "Send reviewed text and read progress. Cancellation is unavailable." : Card?.Purpose ?? "Preview file moves and approve each batch on this PC.";
        public string Model => Connected ? "Model managed by the other app" : Organizer ? "No model needed" : Card!.Model?.ToString() ?? "Choose a model before running";
        public Entry? Current => Snapshot.Current;
        public Entry? Latest => Snapshot.Latest;
        public bool HasLatest => Latest != null;
        public bool NoHistory => !HasLatest && !Organizer;
        public bool Disabled => Registration.Availability == Core.Agents.Readiness.Disabled;
        public string Readiness => Offline ? "Offline" : Connected ? "Paired" : Organizer && Disabled ? "Blocked" :
            Registration.Availability == Core.Agents.Readiness.NeedsSetup ? "Needs setup" : Registration.Availability.ToString();
        public string Toggle => Disabled ? "Enable" : "Disable";
        public bool Paused => Registration.Paused;
        public bool GameMode => Registration.GameMode;
        public string State => Snapshot.Work.ToString();
        public string Last => Latest is { Connected: true, Stage: Stage.Interrupted } ? "Outcome unknown · View activity" : Latest is { } e ? $"Last task {e.Stage.ToString().ToLowerInvariant()} · {Relative(e)}" :
            Organizer ? $"{Snapshot.Decisions.Count} decisions this session" : "No tasks yet";
        public string StatusLine => $"{Readiness}   ·   {State}";
        public string CostToday => Connected ? "Unknown" : Organizer ? "—" : Cost(Today);
        public string Counts => Organizer ? $"{Snapshot.Decisions.Count} recent decisions this session" :
            $"{Tasks.Length} {(Tasks.Length == 1 ? "task" : "tasks")}   ·   {Tasks.Count(t => t.Stage == Stage.Completed)} successful   ·   {Tasks.Count(t => t.Stage == Stage.Failed)} failed";
        private string AgentCaps => Registration.Identity.Profile?.Options is { } o ?
            $"\nAgent limits  ·  {ShowCaps(o.DailyCalls, o.Seconds, o.DailyUsd, o.MonthlyUsd)}" : "";
        public string Consumption => Connected ? "Usage and costs are unavailable. The other app controls spending." : Organizer ? "File moves use no model requests." :
            $"{Today.Calls} calls   ·   {Count(Today.Input, Today.MissingInput, Today.Calls)} input tokens   ·   {Count(Today.Output, Today.MissingOutput, Today.Calls)} output tokens\nEstimated today   {CostToday}     ·     Shared daily budget   {Daily}{AgentCaps}";
        public Entry[] Outputs => Tasks.Where(e => e.HasResult).Take(3).ToArray();
        public bool NoOutputs => !Organizer && Outputs.Length == 0;
        public string PauseLabel => Paused ? "Resume queue" : "Pause queue";
        public string StateNote => Remote ? Offline ? "Access ended. Connect again with a new secret." :
            Current?.Status ?? "Remote access is temporary. Review each task before sending." : Offline ? "Restart the app and pair again. Saved results stay on this PC." : Connected ? Current?.Status ?? "Paired for this session. The app may use the internet." : Current?.Status ?? (Approval ? "Waiting for tool approval" : Step ? "Waiting for step review" :
            Registration.HoldReason ?? (Organizer ? Access : Disabled ? "Enable this agent to run a task." :
            Card!.Available ? "Review each request before sending." : "Connect a model to start."));
    }

    public AgentRow? ResolveAgent(string id)
    {
        var snapshot = session.Registry.Inspect(id, builtInTarget, indexed);
        if (snapshot == null) return null;
        var registration = snapshot.Registration;
        var agent = registration.Identity;
        var card = agent.Runtime != AgentRuntime.Model ? null : new Card(new Choice(agent.Profile, agent.Template!.Value),
            registration.Model, registration.Availability == Readiness.Ready);
        return new(snapshot, card, Usage.Sum(usage.Where(u => u.Day == usageDay && u.Agent == id)), Cap(Policy.DailyUsd));
    }

    public IEnumerable<AgentRow> Managed() => session.Registry.Instances.Select(a => ResolveAgent(a.Id)).OfType<AgentRow>();

    public void RefreshQueue()
    {
        if (History.Any(e => e.Stage == Stage.Queued))
        {
            History = session.QueuePositions(History);
            IndexHistory();
        }
        Refresh();
    }

    public void ToggleGaming(AgentRow row)
    {
        if (!row.Organizer) session.Tasks.HoldForGames(row.Id, !row.GameMode);
        RefreshQueue();
    }

    public void TogglePause(AgentRow row)
    {
        if (!row.Organizer) session.Tasks.PauseAgent(row.Id, !row.Paused);
        RefreshQueue();
    }

    public async Task<string> SaveLimitsAsync(string[] fields, bool saver, bool battery)
    {
        if (fields.Length != 8) return "Check all eight settings.";
        var values = new decimal[fields.Length];
        for (var i = 0; i < fields.Length; i++)
        {
            var number = fields[i].Trim().Replace(',', '.');
            if (!decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n)
                || n > 1000000 || (i < 4 && decimal.Truncate(n) != n) || decimal.Round(n, 6) != n)
                return "Enter positive numbers or zero, without thousands separators. Use whole numbers for tasks, seconds, calls and warnings. Prices support six decimal places.";
            values[i] = n;
        }
        var policy = new Limits((int)values[0], (int)values[1], (int)values[2], values[4], values[5], values[6], values[7], (int)values[3], saver, battery);
        if (!policy.Valid) return "Choose 1–4 active tasks, up to 86,400 seconds and a warning from 0–100. Set both cloud rates before using a budget.";
        try
        {
            await Task.Run(() => session.SetLimits(policy));
            RefreshQueue();
            return "Saved. New limits apply to future admissions and dispatches. Running tasks keep their original limits.";
        }
        catch (StorageException) { return "Unable to save limits. Check local storage and try again."; }
    }
}
