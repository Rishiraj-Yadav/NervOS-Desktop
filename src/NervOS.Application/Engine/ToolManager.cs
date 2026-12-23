using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Engine;

public readonly record struct ToolAgent(Template Template, Guid? Id = null, int Version = 0, bool IsOrganizer = false)
{
    public static ToolAgent Organizer => new(Template.Writing, IsOrganizer: true);
}
public enum ToolOutcome { Pending, Completed, Denied, Revoked, Blocked, Busy, Stale, Partial, Failed, Uncertain }
public sealed record ToolDecision(DateTimeOffset Time, ToolAgent Agent, string ToolId, ToolOutcome Outcome, bool Restoring = false);
public sealed record ToolResult(ToolOutcome Outcome, string? Output = null, PatchSummary? Changes = null)
{
    public override string ToString() => Outcome.ToString();
}

public sealed class ToolApproval
{
    public Guid Id { get; } = Guid.NewGuid();
    public ToolAgent Agent { get; }
    public string AgentName { get; }
    public ToolDefinition Tool { get; }
    public string Scope { get; }
    public string Preview { get; }
    public DocumentInput? Patch { get; init; }
    internal McpTool? External { get; init; }
    public bool IsExternal => External != null;
    internal IFilePlan? Plan { get; init; }
    public string Title => Plan?.Restoring == true ? "Return files to their original folder" : Tool.Name;
    public string CancelLabel => Plan == null ? "Deny" : Plan.Restoring ? "Cancel undo" : "Cancel move";
    public string ApproveLabel => IsExternal ? "Send to tool once" : Plan == null ? "Approve once" : Plan.Restoring ? "Move files back" : "Approve and move";
    public DateTimeOffset Created { get; } = DateTimeOffset.Now;

    internal ToolApproval(ToolAgent agent, string name, ToolDefinition tool, string scope, string preview)
    {
        Agent = agent;
        AgentName = name;
        Tool = tool;
        Scope = scope;
        Preview = preview;
    }
}

public interface IToolManager
{
    ToolApproval? Pending { get; }
    IReadOnlyList<ToolDecision> Decisions { get; }
    ToolPermission Permission(ToolAgent agent, string id);
    bool SetPermission(ToolAgent agent, string id, ToolPermission permission);
    ToolResult Request(ToolAgent agent, string id, string input);
    bool CanUndo { get; }
    ToolResult Organize(string[] paths);
    ToolResult RequestUndo();
    ToolResult Decide(Guid id, bool approve);
}

internal sealed partial class ToolManager(ExecutionState state, IAgentManager agents, IDocuments? documents, IFileOrganizer? organizer, IMcpClient? client, IModelManager models, bool hasGmail = false) : IToolManager
{
    internal event Action<ToolAgent>? ExternalChanged;
    private readonly Dictionary<(ToolAgent Agent, string ToolId), ToolPermission> permissions = [];
    private readonly List<ToolDecision> decisions = [];
    private ToolApproval? pending;
    private long revision;

    public ToolApproval? Pending { get { lock (state.Gate) return pending; } }
    public IReadOnlyList<ToolDecision> Decisions { get { lock (state.Gate) return decisions.ToArray(); } }

    private string? Resolve(ToolAgent agent, ToolDefinition tool)
    {
        if (state.Stopping) return null;
        if (tool.Id == ToolRegistry.External && ((client == null && !hasGmail) || models.LocalOnly)) return null;
        if (agent.IsOrganizer || tool.Id == ToolRegistry.Organize)
            return agent == ToolAgent.Organizer && tool.Id == ToolRegistry.Organize && organizer != null ? OrganizerPolicy.Name : null;
        if (agent.Id == null)
            return agent.Version == 0 && Enum.IsDefined(agent.Template) ? agent.Template.Describe().Name : null;

        var profile = agents.Profiles.FirstOrDefault(a => a.Id == agent.Id);
        return agent.Template == Template.Writing && profile != null && profile.Version == agent.Version
            && ToolRegistry.CanUse(profile, tool) ? profile.Name : null;
    }

    public ToolPermission Permission(ToolAgent agent, string id)
    {
        lock (state.Gate)
        {
            if (ToolRegistry.Find(id) is not { } tool || Resolve(agent, tool) == null) return ToolPermission.Denied;
            return permissions.GetValueOrDefault((agent, id), ToolPermission.Ask);
        }
    }

    public bool SetPermission(ToolAgent agent, string id, ToolPermission permission)
    {
        lock (state.Gate)
        {
            if (ToolRegistry.Find(id) is not { } tool || Resolve(agent, tool) == null ||
                permission != ToolPermission.Denied && !ToolRegistry.Permits(id, permission)) return false;
            if (Permission(agent, id) == permission) return true;
            if (agent.IsOrganizer) moveGeneration++;
            if (calling?.Agent == agent && id == ToolRegistry.External) Disconnect();
            permissions[(agent, id)] = permission;
            if (id == ToolRegistry.External) ExternalChanged?.Invoke(agent);
            revision++;
            if (pending?.Agent == agent && pending.Tool.Id == id) Finish(pending, ToolOutcome.Revoked);
            return true;
        }
    }

    public ToolResult Request(ToolAgent agent, string id, string input)
    {
        long start;
        var tool = ToolRegistry.Find(id);
        string? name;
        lock (state.Gate)
        {
            if (pending != null || Occupied) return new(ToolOutcome.Busy);
            if (id is ToolRegistry.Organize or ToolRegistry.External || tool == null || (name = Resolve(agent, tool)) == null ||
                Permission(agent, id) == ToolPermission.Denied || string.IsNullOrWhiteSpace(input))
                return new(ToolOutcome.Blocked);
            if (!tool.RequiresDocument)
            {
                if (input.Length > Review.MaxCharacters) return new(ToolOutcome.Blocked);
                return Admit(new(agent, name, tool, $"Typed text · {input.Length:N0} characters", input));
            }
            start = revision;
        }

        // Explicit user import freezes the selected version. Never hold admission during file I/O.
        if (documents == null) return new(ToolOutcome.Blocked);
        var file = id switch
        {
            ToolRegistry.Metadata => documents.Metadata(input),
            ToolRegistry.Patch => documents.ReadPatch(input),
            _ => documents.Read(input)
        };
        lock (state.Gate)
        {
            if (start != revision || Resolve(agent, tool) != name) return new(ToolOutcome.Stale);
            if (pending != null || Occupied) return new(ToolOutcome.Busy);
            var scope = $"{file.Name} · {Path.GetExtension(file.Name).TrimStart('.').ToUpperInvariant()} · {file.Bytes:N0} bytes";
            return Admit(new(agent, name, tool, scope, id == ToolRegistry.Metadata ? "" : file.Text)
            {
                Patch = id == ToolRegistry.Patch ? file : null
            });
        }
    }

    private ToolResult Admit(ToolApproval request)
    {
        var access = Permission(request.Agent, request.Tool.Id);
        if (access == ToolPermission.Denied) return new(ToolOutcome.Blocked);
        if (access == ToolPermission.Allowed) return Execute(request);
        pending = request;
        revision++;
        return new(ToolOutcome.Pending);
    }

    public ToolResult Decide(Guid id, bool approve)
    {
        ToolApproval claimed;
        long generation;
        lock (state.Gate)
        {
            if (pending is not { } request || request.Id != id) return new(ToolOutcome.Stale);
            if (!approve) return Finish(request, ToolOutcome.Denied);
            if (Permission(request.Agent, request.Tool.Id) != ToolPermission.Ask) return Finish(request, ToolOutcome.Revoked);
            if (request.IsExternal) return new(ToolOutcome.Blocked);
            if (request.Plan == null) return Execute(request);
            claimed = request;
            pending = null;
            moving = true;
            generation = moveGeneration;
        }
        return ApplyPlan(claimed, generation);
    }

    private ToolResult Execute(ToolApproval request)
    {
        if (request.Patch != null)
        {
            var changes = PatchSummary.Parse(request.Preview);
            return changes == null ? Finish(request, ToolOutcome.Failed)
                : Finish(request, ToolOutcome.Completed, request.Preview) with { Changes = changes };
        }
        var output = request.Tool.Id switch
        {
            ToolRegistry.Metadata => request.Scope,
            ToolRegistry.Extract => request.Preview,
            ToolRegistry.Statistics => Statistics(request.Preview),
            _ => null
        };
        return Finish(request, output == null ? ToolOutcome.Blocked : ToolOutcome.Completed, output);
    }

    private static string Statistics(string text)
    {
        int words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        int lines = 0;
        foreach (var line in text.AsSpan().EnumerateLines()) lines++;
        return $"{words:N0} words · {text.Length:N0} characters · {lines:N0} lines";
    }

    private ToolResult Finish(ToolApproval request, ToolOutcome outcome, string? output = null)
    {
        pending = null;
        decisions.Insert(0, new(DateTimeOffset.Now, request.Agent, request.Tool.Id, outcome, request.Plan?.Restoring == true));
        if (decisions.Count > 20) decisions.RemoveAt(20);
        return new(outcome, output);
    }

    // Called under the engine gate on profile reload, suspend and shutdown.
    internal void Revalidate(bool reset)
    {
        revision++;
        if (reset || calling != null && Resolve(calling.Agent, calling.Tool) == null) Disconnect();
        if (reset) { undo = null; moveGeneration++; }
        if (pending != null && (reset || Resolve(pending.Agent, pending.Tool) == null))
            Finish(pending, ToolOutcome.Revoked);
        foreach (var key in permissions.Keys.ToArray())
            if (reset || Resolve(key.Agent, ToolRegistry.Find(key.ToolId)!) == null) permissions.Remove(key);
    }
}
