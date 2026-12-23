using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Engine;

public sealed class AgentEngine : IAgentEngine
{
    private readonly ExecutionState state = new();
    private readonly IWritingStore store;
    private readonly IDocuments? documents;
    private readonly AgentManager agents;
    private readonly ModelManager models;
    private readonly TaskManager tasks;

    public ICompanionGateway Companion { get; }
    public IAgentRegistry Registry { get; }
    public IAgentManager Agents => agents;
    public IModelManager Models => models;
    public PluginManager Plugins { get; }
    public IMcpGateway Mcp { get; }
    public IToolManager Tools { get; }
    public IStepRunner Steps => tasks;
    public ITaskManager Tasks => tasks;

    public AgentEngine(IWritingStore store, ICredentials credentials, ICloud cloud,
        ILocalModels? local = null, IDocuments? documents = null, IFileOrganizer? organizer = null, IMcpClient? mcp = null, Func<bool>? onBattery = null, Func<bool>? gaming = null,
        ICompanionClient? companion = null, TimeProvider? clock = null, IGmail? gmail = null)
    {
        this.store = store;
        this.documents = documents;
        models = new ModelManager(state, store, credentials, cloud, local, RevokeCloud);
        agents = new AgentManager(state, store, models, RevokeAgent);
        var tools = new ToolManager(state, agents, documents, organizer, mcp, models, gmail != null);
        Plugins = new PluginManager(state, models, tools, gmail);
        state.ToolsInvalidated += Plugins.Invalidate;
        tools.ExternalChanged += Plugins.Block;
        Mcp = tools;
        Tools = tools;
        state.ToolsInvalidated += tools.Revalidate;
        var host = new NativeAgentHost(cloud, local);
        tasks = new TaskManager(state, store, agents, models, host, onBattery, gaming);
        Companion = new CompanionGateway(state, models, tasks, store, companion, clock ?? TimeProvider.System);
        state.ToolsInvalidated += reset => { if (reset) Companion.Disconnect(); };
        Registry = new AgentRegistry(state, agents, models, tools, tasks, Companion);
    }

    // Internal revocation callbacks execute under the same gate as admission.
    private void RevokeCloud()
    {
        if (models.LocalOnly) { Plugins.Clear(); Mcp.Disconnect(); Companion.Disconnect(); }
        tasks.Revoke(r => !r.Connection.Target.Local);
    }
    private void RevokeAgent(Guid id) => tasks.Revoke(r => r.Agent?.Id == id);

    public Failure Restore()
    {
        lock (state.Gate)
        {
            tasks.Policy = store.Limits();
            agents.LoadCatalog();
            agents.ReloadProfiles();
            return models.Restore();
        }
    }

    public bool RevealExport(string path) => documents?.RevealExport(path) == true;

    public DocumentInput ReadDocument(string path) =>
        documents?.Read(path) ?? throw new DocumentException("Document support is unavailable.");

    public ExportState Export(string path, string output, Entry? saved, bool confirmed)
    {
        bool requireNew;
        lock (state.Gate) requireNew = saved?.SourceName != null && !state.DocumentResults.Contains(saved.Id);
        return documents?.Export(path, output, confirmed, requireNew) ?? ExportState.Failed;
    }

    public List<Entry> History() => QueuePositions(store.History());

    public List<Entry> QueuePositions(IReadOnlyList<Entry> items)
    {
        var position = 0;
        var queued = items.Where(e => e.Stage == Stage.Queued).OrderBy(e => e.QueueOrder).Select(e =>
        {
            var hold = tasks.HoldReason(e.InstanceKey, e.Target);
            return e with { Position = hold == null ? ++position : 0, Hold = hold };
        });
        var cancellable = Companion.CancellableTask;
        var running = items.Where(e => e.Stage is Stage.Running or Stage.Cancelling)
            .Select(e => e.Connected ? e with { AppCanCancel = e.Id == cancellable, AppCancelRequested = Companion.Cancelling } : e);
        return [.. running, .. queued, .. items.Where(e => e.Finished)];
    }

    public List<TaskEvent> Events(Guid id) => store.Events(id);
    public Limits Limits() => tasks.Policy;
    public void SetLimits(Limits value)
    {
        lock (state.Gate)
        {
            if (!value.Valid) throw new ArgumentException(nameof(value));
            store.SetLimits(value);
            tasks.Policy = value;
        }
    }

    public List<Usage> Month(DateOnly day) => store.Month(day);
    public DesktopOptions Options() => store.Options();
    public void SetOptions(DesktopOptions options) => store.SetOptions(options);
    public string? ReadResult(Guid id) => store.Result(id);

    public void Delete(Guid id, bool includeHistory, bool confirmed)
    {
        if (!confirmed) return;
        lock (state.Gate)
        {
            store.Delete(id, includeHistory);
            tasks.ResultDeleted(id);
        }
    }
}

// Only shared admission state belongs here. No provider awaits hold Gate.
internal sealed class ExecutionState
{
    public object Gate { get; } = new();
    public Review? Pending { get; set; }
    public event Action<bool>? ToolsInvalidated;
    public void RevalidateTools(bool reset) => ToolsInvalidated?.Invoke(reset);
    public volatile bool Stopping;
    public volatile Task? AppWork;
    public HashSet<Guid> DocumentResults { get; } = [];
}
