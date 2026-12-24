using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Ports;

public sealed class Reply(Failure failure, string? text = null, Guid? taskId = null, Tokens? usage = null)
{
    public Tokens? Usage { get; } = usage;
    public Guid? TaskId { get; } = taskId;
    public Failure Failure { get; } = failure;
    public string? Text { get; } = text;
}

public interface ICloud
{
    Task<Failure> TestAsync(string key, Destination target, CancellationToken token);
    Task<Reply> WriteAsync(string key, Review review, CancellationToken token);
}

public interface ICredentials
{
    void Put(Connection connection, string key);
    string? Read(Connection connection);
    void Forget(Connection connection);
}

public sealed class CredentialException : Exception;
public sealed class StorageException : Exception;

public sealed record DesktopOptions(bool QuitOnClose = false, bool MuteNotifications = false, bool TrayExplained = false);
public sealed record TaskEvent(DateTime AtUtc, Stage Stage, Failure Failure, int Attempt = 1);
public sealed record StepTag(Guid RunId, int Number, string Name);
public sealed record Entry(Guid Id, Destination Target, DateTime UpdatedUtc, Stage Stage, Failure Failure, bool HasResult,
    Guid? AgentId, string AgentName, int AgentVersion, string? SourceName = null, long QueueOrder = 0,
    Guid? RunId = null, int? StepNumber = null, string? StepName = null, string? BuiltInKey = null, Guid? ExternalId = null)
{
    public bool Active => Stage is Stage.Queued or Stage.Running or Stage.Cancelling;
    public bool Connected => ExternalId != null;
    public bool CanRepeat => Finished && !Connected;
    public bool AppCanCancel { get; init; }
    public bool AppCancelRequested { get; init; }
    public bool CanCancel => Connected ? AppCanCancel : Stage is Stage.Queued or Stage.Running;
    public bool Finished => !Active;
    public string InstanceKey => Connected ? "connected:" + Target.Digest : AgentId?.ToString() ?? BuiltInKey ?? $"unassigned:{Id}";
    public string? Hold { get; init; }
    public string WorkLabel => AppCancelRequested ? "Cancelling" : Hold == null ? Stage.ToString() : "Paused";
    public int Position { get; init; }
    public string DisplayName => RunId == null ? AgentName : $"{AgentName} · Step {StepNumber} · {StepName}";
    public string Summary => $"{DisplayName} · v{AgentVersion} · {Target} · {UpdatedUtc.ToLocalTime():g}" +
        (SourceName == null ? "" : $" · {SourceName}");
    public bool IsRewrite => InstanceKey == AgentKeys.Writing;
    public string RepeatLabel => RunId == null ? "Run again" : "New task";
    public string OpenLabel => IsRewrite ? "Open rewrite" : "Open result";
    public string Status => AppCancelRequested ? "Waiting for the app to confirm cancellation." : Connected && Stage == Stage.Interrupted ?
        "Outcome unknown · Check the other app before sending another task." :
        Stage == Stage.Completed && !HasResult ? "Result deleted" :
        Stage == Stage.Queued && Hold != null ? $"Paused · {Hold}" :
        Stage == Stage.Queued ? $"Queued · position {Position}" :
        Stage == Stage.Interrupted ? "Interrupted · Review again before running. A sent request may have been processed." :
        Stage == Stage.Cancelling ? "Cancelling · Provider processing or billing is still possible." :
        Failure == Failure.None ? Stage.ToString() : $"{Stage} · {Failure}";
}

public interface IConnectedStore
{
    void BeginConnected(Guid id, Guid review, Guid pairing, Guid externalId, string name, string fingerprint);
}

public interface IWritingStore
{
    Limits Limits();
    void SetLimits(Limits value);
    List<Usage> Month(DateOnly day);
    DesktopOptions Options();
    void SetOptions(DesktopOptions options);
    List<TaskEvent> Events(Guid id);
    Connection? Current();
    void SetConnection(Connection? connection);
    void Begin(Guid id, Guid reviewId, Connection connection, AgentProfile? agent = null, Template template = Template.Writing, StepTag? step = null);
    bool LocalOnly();
    void SetLocalOnly(bool enabled);
    List<AgentProfile> Profiles();
    void SaveProfile(AgentProfile profile);
    void RemoveProfile(Guid id, int version);
    void Move(Guid id, Stage from, Stage to, Failure failure = Failure.None, string? result = null, string? sourceName = null, Usage? usage = null);
    List<Entry> History();
    string? Result(Guid id);
    void Delete(Guid id, bool includeHistory);
}
