using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Engine;

public enum AgentWork { Idle, Running, Cancelling, Queued, Paused, Waiting }

public sealed record AgentSnapshot(AgentRegistration Registration, Entry[] Tasks, bool Approval, bool Step,
    IReadOnlyList<(ToolDefinition Tool, ToolPermission? Permission)> Permissions, IReadOnlyList<ToolDecision> Decisions)
{
    public Entry? Current => Tasks.FirstOrDefault(e => e.Active);
    public Entry? Latest => Tasks.FirstOrDefault(e => e.Finished);
    public AgentWork Work => Current?.Stage switch
    {
        Stage.Cancelling => AgentWork.Cancelling,
        Stage.Running when Current.AppCancelRequested => AgentWork.Cancelling,
        Stage.Running => AgentWork.Running,
        Stage.Queued when Current.Hold != null => AgentWork.Paused,
        Stage.Queued => AgentWork.Queued,
        _ when Approval || Step => AgentWork.Waiting,
        _ when Registration.HoldReason != null => AgentWork.Paused,
        _ => AgentWork.Idle
    };

    public string? CannotInspect => Current == null && !Approval && !Step ? "No active task" : null;
    public string? CannotCancel => Current?.CanCancel == true ? null : "No cancellable task";
}

public interface IAgentRegistry
{
    IReadOnlyList<AgentIdentity> Instances { get; }
    AgentRegistration? Resolve(string id, Destination? defaultModel);
    AgentSnapshot? Inspect(string id, Destination? defaultModel, ILookup<string, Entry> history);
}

internal sealed class AgentRegistry(ExecutionState state, IAgentManager agents, IModelManager models,
    IToolManager tools, TaskManager tasks, ICompanionGateway companion) : IAgentRegistry
{
    private CompanionInfo? linked;
    private IReadOnlyList<AgentProfile>? source;
    private IReadOnlyList<AgentIdentity> instances = [];
    private Dictionary<string, AgentIdentity> byId = [];

    private void Sync()
    {
        if (ReferenceEquals(source, agents.Profiles) && linked == (companion.Paired ?? companion.Offline)) return;
        linked = companion.Paired ?? companion.Offline;
        var definitions = Enum.GetValues<Template>().Select(t =>
            new AgentIdentity(AgentKeys.For(null, t), t.Describe().Name, AgentOrigin.Native, AgentRuntime.Model, t, null));
        var custom = agents.Profiles.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new AgentIdentity(p.Id.ToString(), p.Name, AgentOrigin.Native, AgentRuntime.Model, Template.Writing, p));
        var rows = definitions.Concat(custom).Append(new(AgentKeys.Organizer, OrganizerPolicy.Name,
            AgentOrigin.Native, AgentRuntime.FileOrganizer, null, null)).ToArray();
        if (linked != null)
            rows = [.. rows, new AgentIdentity(linked.Address.Key, linked.DisplayName, AgentOrigin.Connected, AgentRuntime.Companion, null, null) { SupportsCancel = linked.SupportsCancel }];
        byId = rows.ToDictionary(x => x.Id);
        instances = Array.AsReadOnly(rows);
        source = agents.Profiles;
    }

    public IReadOnlyList<AgentIdentity> Instances
    {
        get { lock (state.Gate) { Sync(); return instances; } }
    }

    // The caller supplies the same metadata snapshot used by Activity and Results.
    // Never load saved content or call a provider while browsing the directory.
    public AgentSnapshot? Inspect(string id, Destination? defaultModel, ILookup<string, Entry> history)
    {
        lock (state.Gate)
        {
            if (Resolve(id, defaultModel) is not { } registration) return null;
            var agent = registration.Identity;
            if (agent.Connected) return new(registration, history[id].ToArray(), false, false, [], []);
            var owner = agent.Organizer ? ToolAgent.Organizer :
                new ToolAgent(agent.Template!.Value, agent.Profile?.Id, agent.Profile?.Version ?? 0);
            var permissions = ToolRegistry.All.Where(t => agent.Organizer == (t.Id == ToolRegistry.Organize))
                .Select(t => (t, agent.Profile != null && !ToolRegistry.CanUse(agent.Profile, t)
                    ? (ToolPermission?)null : tools.Permission(owner, t.Id))).ToArray();
            var decisions = tools.Decisions.Where(d => d.Agent == owner).ToArray();
            var waiting = !agent.Organizer && agent.Profile == null && tasks.WaitingForReview(agent.Template);
            return new(registration, agent.Organizer ? [] : history[id].ToArray(), tools.Pending?.Agent == owner,
                waiting, permissions, decisions);
        }
    }

    public AgentRegistration? Resolve(string id, Destination? defaultModel)
    {
        lock (state.Gate)
        {
            Sync();
            if (!byId.TryGetValue(id, out var agent)) return null;
            if (agent.Connected) return new(agent, null, companion.Paired == null ? Readiness.Offline : Readiness.Ready, false, false, null);
            if (agent.Organizer)
            {
                var allowed = tools.Permission(ToolAgent.Organizer, ToolRegistry.Organize) == ToolPermission.Ask;
                return new(agent, null, allowed ? Readiness.Ready : Readiness.Disabled, false, false, null);
            }
            var model = agent.Profile?.Target ?? defaultModel;
            var availability = agent.Profile?.Enabled == false ? Readiness.Disabled :
                model != null && models.CanUse(model) ? Readiness.Ready : Readiness.NeedsSetup;
            return new(agent, model, availability, tasks.Paused(id), tasks.GameHoldEnabled(id), tasks.HoldReason(id, model));
        }
    }
}
