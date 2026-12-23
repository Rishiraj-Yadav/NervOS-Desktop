using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    public sealed record Match(string Group, string Label, Choice? Agent, Entry? Result, bool Organizer = false, string? ConnectedKey = null);
    public sealed record Card(Choice Choice, Destination? Model, bool Available)
    {
        public string Icon => Choice.Agent is { } profile ? profile.Options.Icon switch
        {
            ProfileIcon.Pencil => "\uE70F",
            ProfileIcon.Book => "\uE82D",
            ProfileIcon.Document => "\uE8A5",
            ProfileIcon.Star => "\uE734",
            ProfileIcon.Calendar => "\uE787",
            _ => "\uE77B"
        } : Choice.Template switch
        { Template.Study => "\uE82D", Template.Document => "\uE8A5", _ => "\uE70F" };
        public string Purpose => Choice.Agent?.Description ?? Choice.Template.Describe().Purpose;
        public string Instructions => Choice.Agent?.Instructions ?? Choice.Template.Describe().Prompt;
        public bool Disabled => Choice.Agent?.Enabled == false;
        public string Access => Choice.Agent?.AllowDocuments == false ? "Text only" : "Text, PDF or TXT";
        public string Action => Disabled ? "Enable" : Available ? "Run task" : "Connect model";
    }
    public bool NoSavedWork => EmptyResults && !StorageUnavailable;
    public bool Welcome => ShowWelcome && !StorageUnavailable && session.Agents.Profiles.Count == 0;
    public bool Returning => !Welcome;
    public bool StorageUnavailable { get; private set; }
    public bool HasDraft => HasDocument || draft.Length != 0 || Reviewing || Concise;
    public int Running => History.Count(e => e.Stage == Stage.Running);
    public int Queued => History.Count(e => e.Stage == Stage.Queued);
    public bool Inactive => !Sending;
    public string Footer => session.Companion.Running ? "Connected app · waiting for response" : Full ? $"Queue full · {ActiveCount} of {session.Tasks.Capacity}" : Sending ? QueueSummary : StorageUnavailable ? "Task history unavailable" : "No active tasks";
    public string Shortcut => $"{PrivacyState.Split(" ·")[0]} · {(LocalOnly || Local ? "Ollama" : session.Models.Connection?.Target.Provider.ToString() ?? "Set up")}";
    private bool cloudChecked, localChecked;
    public string CloudSummary => LocalOnly ? "Blocked by local-only" : !HasConnection ? "Not configured" :
        !session.Models.Connected ? "Unavailable · reconnect" : $"{session.Models.Connection!.Target} · {(cloudChecked ? "Checked this session" : "Configured")}";
    public string LocalSummary => session.Models.LocalModels.Count > 0 ? $"Checked this session · {session.Models.LocalModels.Count} models" : localChecked ? "Unavailable" : "Not checked";
    public IEnumerable<Entry> Recent => Results.Take(3);
    public IEnumerable<Entry> ActiveTasks => History.TakeWhile(e => e.Active);
    public Entry? Issue => History.FirstOrDefault(e => e.Finished) is { Stage: Stage.Failed or Stage.Interrupted } e &&
        e.UpdatedUtc > DateTime.UtcNow.AddDays(-1) ? e : null;
    public static string Relative(Entry e)
    {
        var age = DateTime.UtcNow - e.UpdatedUtc;
        return age.TotalMinutes < 1 ? "Just now" : age.TotalHours < 1 ? $"{(int)age.TotalMinutes} min ago" :
            age.TotalDays < 1 ? $"{(int)age.TotalHours} hr ago" : e.UpdatedUtc.ToLocalTime().ToString("d");
    }

    private static bool Contains(string value, string query) => value.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase);
    private static bool Matches(Entry e, string query) => Contains(e.DisplayName, query) || Contains(e.SourceName ?? "", query) || Contains(e.Target.Model, query);
    public IEnumerable<Match> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) yield break;
        foreach (var identity in session.Registry.Instances.Where(a => Contains(a.Name, query)))
            yield return identity.Connected ? new("Connected app", identity.Name, null, null, ConnectedKey: identity.Id) :
                new("Agents", identity.Name, identity.Organizer ? null : new Choice(identity.Profile, identity.Template!.Value), null, identity.Organizer);
        foreach (var e in Results.Where(e => Matches(e, query)))
            yield return new("Results", e.Summary, null, e);
    }

    public static string Key(Choice c) => AgentKeys.For(c.Agent, c.Template);
    private static string Key(Entry e) => e.InstanceKey;
    private ILookup<string, Entry> indexed = Array.Empty<Entry>().ToLookup(Key);
    private Dictionary<string, string> labels = new();
    private void IndexHistory()
    {
        indexed = History.ToLookup(Key);
        RebuildFilters();
    }

    private void RebuildFilters()
    {
        var activityKey = labels.FirstOrDefault(pair => pair.Value == agentFilter).Key;
        var resultKey = labels.FirstOrDefault(pair => pair.Value == resultAgent).Key;
        var names = indexed.ToDictionary(g => g.Key, g => g.First().AgentName);
        foreach (var agent in session.Registry.Instances.Where(a => !a.Organizer)) names[agent.Id] = agent.Name;
        var taken = new HashSet<string> { "All agents" };
        labels = new();
        foreach (var group in names.GroupBy(pair => pair.Value))
        {
            var multiple = group.Count() > 1;
            foreach (var (key, name) in group.OrderBy(p => p.Key))
            {
                var tag = key.StartsWith("unassigned:", StringComparison.Ordinal) ? "Unassigned " + key[^8..] :
                    key.StartsWith("builtin:", StringComparison.Ordinal) ? "Built-in" :
                    key.StartsWith("connected:", StringComparison.Ordinal) ? "Connected " + key[^8..] : key[..8];
                var label = multiple || key.StartsWith("unassigned:", StringComparison.Ordinal) ? $"{name} · {tag}" : name;
                while (!taken.Add(label)) label += " ·";
                labels[key] = label;
            }
        }
        AgentFilters = ["All agents", .. labels.Values.Order()];
        agentFilter = labels.GetValueOrDefault(activityKey ?? "", AgentFilters[0]);
        resultAgent = labels.GetValueOrDefault(resultKey ?? "", AgentFilters[0]);
    }
    private bool AgentMatches(Entry e, string filter) => filter == AgentFilters[0] || labels[Key(e)] == filter;
    public void FilterConnected(string key) => AgentFilter = labels.GetValueOrDefault(key, AgentFilters[0]);
    public void FilterAgent(Choice c) => AgentFilter = labels[Key(c)];
    public IEnumerable<AgentRow> Cards(string query, int kind, int state) =>
        Managed().Where(r => Contains(r.Name, query) && (kind == 0 || (r.Connected ? 3 : r.Registration.Identity.Profile?.Package != null ? 4 : r.Custom ? 2 : 1) == kind))
            .Where(r => state switch
            {
                1 => !r.Disabled,
                2 => r.Disabled,
                3 => r.Registration.Availability == Readiness.NeedsSetup,
                4 => r.Registration.Availability == Readiness.Ready,
                5 => r.Snapshot.Work == AgentWork.Running,
                6 => r.Snapshot.Work is AgentWork.Queued or AgentWork.Waiting,
                7 => r.Snapshot.Work == AgentWork.Paused,
                8 => r.Offline,
                _ => true
            });

    private string resultAgent = "All agents";
    public string ResultAgent
    {
        get => resultAgent;
        set { if (value != null && value != resultAgent) { resultAgent = value; UpdateResults(); } }
    }
    public string ResultQuery { get; set; } = "";
    public int DateIndex { get; set; }
    public bool Oldest { get; set; }
    public IEnumerable<Entry> VisibleResults
    {
        get
        {
            var first = DateIndex switch { 1 => DateTime.Today, 2 => DateTime.Today.AddDays(-6), 3 => DateTime.Today.AddDays(-29), _ => DateTime.MinValue };
            var rows = Results.Where(e => e.UpdatedUtc.ToLocalTime() >= first && AgentMatches(e, resultAgent) && Matches(e, ResultQuery));
            return Oldest ? rows.Reverse() : rows;
        }
    }
    public bool NoResultsMatch => !EmptyResults && !VisibleResults.Any();
    public IEnumerable<Entry> RelatedSteps => Opened?.RunId is Guid id
        ? Results.Where(entry => entry.RunId == id && entry.Id != Opened.Id).OrderBy(entry => entry.StepNumber) : [];
    public bool HasRelatedSteps => RelatedSteps.Any();
    public int SavedCount => Results.Count();
    public void UpdateResults()
    {
        if (Opened != null && !VisibleResults.Any(e => e.Id == Opened.Id)) CloseResult();
        PropertyChanged?.Invoke(this, new(nameof(VisibleResults)));
        PropertyChanged?.Invoke(this, new(nameof(NoResultsMatch)));
    }
}
