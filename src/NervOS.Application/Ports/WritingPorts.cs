using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Ports;

public sealed class Reply(Failure failure, string? text = null, Guid? taskId = null)
{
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
public sealed record TaskEvent(DateTime AtUtc, Stage Stage, Failure Failure);
public sealed record Entry(Guid Id, Destination Target, DateTime UpdatedUtc, Stage Stage, Failure Failure, bool HasResult,
    Guid? AgentId, string AgentName, int AgentVersion, string? SourceName = null, long QueueOrder = 0)
{
    public bool Active => Stage is Stage.Queued or Stage.Running or Stage.Cancelling;
    public bool CanCancel => Stage is Stage.Queued or Stage.Running;
    public bool Finished => !Active;
    public int Position { get; init; }
    public string Summary => $"{AgentName} · v{AgentVersion} · {Target} · {UpdatedUtc.ToLocalTime():g}" +
        (SourceName == null ? "" : $" · {SourceName}");
    public bool IsRewrite => AgentId == null && AgentName == AgentProfile.BuiltIn;
    public string OpenLabel => IsRewrite ? "Open rewrite" : "Open result";
    public string Status => Stage == Stage.Completed && !HasResult ? "Result deleted" :
        Stage == Stage.Queued ? $"Queued · position {Position}" :
        Stage == Stage.Interrupted ? "Interrupted · Review again before running. A sent request may have been processed." :
        Stage == Stage.Cancelling ? "Cancelling · Provider processing or billing is still possible." :
        Failure == Failure.None ? Stage.ToString() : $"{Stage} · {Failure}";
}

public interface IWritingStore
{
    DesktopOptions Options();
    void SetOptions(DesktopOptions options);
    List<TaskEvent> Events(Guid id);
    Connection? Current();
    void SetConnection(Connection? connection);
    void Begin(Guid id, Guid reviewId, Connection connection, AgentProfile? agent = null, Template template = Template.Writing);
    bool LocalOnly();
    void SetLocalOnly(bool enabled);
    List<AgentProfile> Profiles();
    void SaveProfile(AgentProfile profile);
    void RemoveProfile(Guid id, int version);
    void Move(Guid id, Stage from, Stage to, Failure failure = Failure.None, string? result = null, string? sourceName = null);
    List<Entry> History();
    string? Result(Guid id);
    void Delete(Guid id, bool includeHistory);
}
