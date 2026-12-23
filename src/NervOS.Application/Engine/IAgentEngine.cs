using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Engine;

/// <summary>One engine per desktop lifetime. Restore before exposing the workspace.</summary>
public interface IAgentEngine
{
    ICompanionGateway Companion { get; }
    IAgentRegistry Registry { get; }
    IAgentManager Agents { get; }
    IModelManager Models { get; }
    IStepRunner Steps { get; }
    PluginManager Plugins { get; }
    IMcpGateway Mcp { get; }
    IToolManager Tools { get; }
    ITaskManager Tasks { get; }
    Failure Restore();
    Limits Limits();
    void SetLimits(Limits value);
    List<Usage> Month(DateOnly day);
    DesktopOptions Options();
    void SetOptions(DesktopOptions options);
    bool RevealExport(string path);
    DocumentInput ReadDocument(string path);
    ExportState Export(string path, string output, Entry? saved, bool confirmed);
    List<Entry> History();
    List<Entry> QueuePositions(IReadOnlyList<Entry> items);
    List<TaskEvent> Events(Guid id);
    string? ReadResult(Guid id);
    void Delete(Guid id, bool includeHistory, bool confirmed);
}

public interface IAgentManager
{
    IReadOnlyList<AgentProfile> Profiles { get; }
    AgentProfile SaveProfile(AgentProfile? original, string name, string description, string instructions,
        Destination target, bool allowDocuments = false, AgentOptions? options = null);
    AgentProfile Install(AgentPackage package, bool reviewed, string name, string description, string instructions,
        Destination target, bool documents, AgentOptions options);
    IReadOnlyList<CatalogItem> Catalog { get; }
    IReadOnlyList<string> Dependents(AgentPackage package);
    void KeepTemplate(AgentProfile profile);
    void RemoveTemplate(AgentPackage package);
    AgentProfile ApplyChange(PackageChange change, bool reviewed, string name, string description, string instructions,
        Destination target, bool documents, AgentOptions options);
    void SetEnabled(AgentProfile agent, bool enabled);
    void Remove(AgentProfile agent);
}

public interface IModelManager
{
    Connection? Connection { get; }
    bool Connected { get; }
    bool LocalOnly { get; }
    IReadOnlyList<Destination> LocalModels { get; }
    bool CanUse(Destination target);
    Failure SetLocalOnly(bool enabled);
    Task<Failure> DiscoverAsync(CancellationToken token);
    Task<Failure> ConnectAsync(Destination target, string key, bool remember, CancellationToken token);
    Task<Failure> TestExistingAsync(Destination target, CancellationToken token);
    void Disconnect();
}

public interface ITaskManager
{
    int Capacity { get; }
    void PauseAgent(string key, bool pause);
    bool Paused(string key);
    bool OnBattery { get; }
    bool Gaming { get; }
    void HoldForGames(string key, bool enabled);
    bool GameHoldEnabled(string key);
    int ActiveCount { get; }
    event Action<EngineEvent>? Changed;
    Review? Prepare(string text, AgentProfile? agent = null, Destination? target = null,
        Template template = Template.Writing, string? sourceName = null, bool concise = false);
    void Discard();
    Task<Reply> SubmitAsync(Review review, string currentText, bool consent);
    void Cancel(Guid? id = null);
    void Suspend();
    Task<bool> StopAsync(TimeSpan timeout);
}
