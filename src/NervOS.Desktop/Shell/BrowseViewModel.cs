using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    public sealed record Match(string Group, string Label, Choice? Agent, Entry? Result);
    public sealed record Card(Choice Choice, Destination? Model, bool Available, IReadOnlyList<Entry> Recent, int Running)
    {
        public string Name => Choice.Agent?.Name ?? Choice.ToString();
        public string Icon => Choice.Agent != null ? "\uE77B" : Choice.Template switch
        { Template.Study => "\uE82D", Template.Document => "\uE8A5", _ => "\uE70F" };
        public string Kind => Choice.Agent == null ? "Built-in" : "Custom";
        public string Purpose => Choice.Agent?.Description ?? Choice.Template.Describe().Purpose;
        public string Instructions => Choice.Agent?.Instructions ?? Choice.Template.Describe().Prompt;
        public bool Disabled => Choice.Agent?.Enabled == false;
        public string Access => Choice.Agent?.AllowDocuments == false ? "Text only" : "Text, PDF or TXT";
        public string State => Disabled ? "Disabled" : Available ? "Enabled" : "Needs setup";
        public string Action => Disabled ? "Enable" : Available ? "Run task" : "Connect model";
        public string Last => (Running > 0 ? $"{Running} running  ·  " : "") +
            (Recent.FirstOrDefault() is { } e ? $"Latest · {e.Stage} · {Relative(e)}" : "No tasks yet");
    }
    public bool NoSavedWork => EmptyResults && !StorageUnavailable;
    public bool Welcome => ShowWelcome && !StorageUnavailable && session.Profiles.Count == 0;
    public bool Returning => !Welcome;
    public bool StorageUnavailable { get; private set; }
    public bool HasDraft => HasDocument || draft.Length != 0 || Reviewing || Concise;
    public int Running => History.Count(e => e.Stage == Stage.Running);
    public int Queued => History.Count(e => e.Stage == Stage.Queued);
    public bool Inactive => !Sending;
    public string Footer => Full ? "Queue full · 4 of 4" : Sending ? QueueSummary : StorageUnavailable ? "Task history unavailable" : "No active tasks";
    public string Shortcut => $"{PrivacyState.Split(" ·")[0]} · {(LocalOnly || Local ? "Ollama" : session.Connection?.Target.Provider.ToString() ?? "Set up")}";
    private bool cloudChecked, localChecked;
    public string CloudSummary => LocalOnly ? "Blocked by local-only" : !HasConnection ? "Not configured" :
        !session.Connected ? "Unavailable · reconnect" : $"{session.Connection!.Target} · {(cloudChecked ? "Checked this session" : "Configured")}";
    public string LocalSummary => session.LocalModels.Count > 0 ? $"Checked this session · {session.LocalModels.Count} models" : localChecked ? "Unavailable" : "Not checked";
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
    private static bool Matches(Entry e, string query) => Contains(e.AgentName, query) || Contains(e.SourceName ?? "", query) || Contains(e.Target.Model, query);
    public IEnumerable<Match> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) yield break;
        foreach (var c in Choices.Where(c => Contains(c.ToString(), query)))
            yield return new("Agents", c.ToString(), c, null);
        foreach (var e in Results.Where(e => Matches(e, query)))
            yield return new("Results", e.Summary, null, e);
    }

    public Card Describe(Choice c)
    {
        var model = c.Agent?.Target ?? builtInTarget;
        var rows = indexed[Key(c)];
        return new(c, model, c.Agent?.Enabled != false && model != null && session.CanUse(model),
            rows.Take(3).ToList(), rows.Count(e => e.Stage == Stage.Running));
    }
    private static string Key(Choice c) => c.Agent?.Id.ToString() ?? c.Template.Describe().Name;
    private static string Key(Entry e) => e.AgentId?.ToString() ?? e.AgentName;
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
        foreach (var c in Choices) names[Key(c)] = c.Agent?.Name ?? c.ToString();
        var taken = new HashSet<string> { "All agents" };
        labels = new();
        foreach (var group in names.GroupBy(pair => pair.Value))
        {
            var multiple = group.Count() > 1;
            foreach (var (key, name) in group.OrderBy(p => p.Key))
            {
                var label = multiple ? $"{name} · {key[..8]}" : name;
                while (!taken.Add(label)) label += " ·";
                labels[key] = label;
            }
        }
        AgentFilters = ["All agents", .. labels.Values.Order()];
        agentFilter = labels.GetValueOrDefault(activityKey ?? "", AgentFilters[0]);
        resultAgent = labels.GetValueOrDefault(resultKey ?? "", AgentFilters[0]);
    }
    private bool AgentMatches(Entry e, string filter) => filter == AgentFilters[0] || labels[Key(e)] == filter;
    public void FilterAgent(Choice c) => AgentFilter = labels[Key(c)];
    public IEnumerable<Card> Cards(string query, int kind, int state) =>
        Choices.Where(c => Contains(c.Agent?.Name ?? c.ToString(), query) && (kind == 0 || (kind == 1) == (c.Agent == null)))
          .Select(Describe).Where(c => state switch { 1 => !c.Disabled, 2 => c.Disabled, 3 => !c.Disabled && !c.Available, _ => true });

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
    public int SavedCount => Results.Count();
    public void UpdateResults()
    {
        if (Opened != null && !VisibleResults.Any(e => e.Id == Opened.Id)) CloseResult();
        PropertyChanged?.Invoke(this, new(nameof(VisibleResults)));
        PropertyChanged?.Invoke(this, new(nameof(NoResultsMatch)));
    }
}
