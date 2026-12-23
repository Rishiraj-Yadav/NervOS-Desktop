using NervOS.Core.Writing;

namespace NervOS.Core.Agents;

public static class AgentKeys
{
    public const string Writing = "builtin:writing";
    public const string Study = "builtin:study";
    public const string Document = "builtin:document";
    public const string Organizer = "builtin:organizer";

    public static string For(AgentProfile? profile, Template template) => profile?.Id.ToString() ?? template switch
    {
        Template.Writing => Writing,
        Template.Study => Study,
        Template.Document => Document,
        _ => throw new ArgumentOutOfRangeException(nameof(template))
    };

    // Compatibility for callers of the original session-only queue controls.
    public static string QueueKey(string key) => key switch
    {
        "Writing Assistant" => Writing,
        "Study Buddy" => Study,
        "Document Assistant" => Document,
        _ => key
    };
}

public enum AgentOrigin { Native, Connected }
public enum AgentRuntime { Model, FileOrganizer, Companion }
public enum Readiness { Ready, NeedsSetup, Disabled, Offline }
public enum AgentAction { Run, Chat, Edit, Duplicate, Remove, Toggle, Queue, Automation, ExternalTools }

public sealed record AgentIdentity(string Id, string Name, AgentOrigin Origin, AgentRuntime Runtime,
    Template? Template, AgentProfile? Profile)
{
    public bool SupportsCancel { get; init; }
    public bool Organizer => Runtime == AgentRuntime.FileOrganizer;
    public int Version => Profile?.Version ?? 1;
    public bool Connected => Origin == AgentOrigin.Connected;
    public bool Remote => Connected && Id.StartsWith("connected:remote:", StringComparison.Ordinal);
    public string Kind => Remote ? "Remote" : Connected ? "Connected" : Profile == null ? "Built-in" : Profile.Package != null ? "Installed" : "Custom";
}

public sealed record AgentRegistration(AgentIdentity Identity, Destination? Model, Readiness Availability,
    bool Paused, bool GameMode, string? HoldReason)
{
    public string? Unavailable(AgentAction action) => action switch
    {
        _ when Identity.Connected && action != AgentAction.Run => "Managed by the other app",
        AgentAction.Automation => "No schedules",
        AgentAction.Remove or AgentAction.Toggle or AgentAction.Edit when Identity.Profile == null => "Built-in agent",
        AgentAction.Chat or AgentAction.Queue or AgentAction.Duplicate or AgentAction.ExternalTools when Identity.Organizer =>
            "File Organizer only moves selected files",
        AgentAction.Run or AgentAction.Chat when Availability == Readiness.Disabled => "Enable first",
        AgentAction.Run when Availability == Readiness.NeedsSetup => "Connect a model first",
        _ => null
    };
}
