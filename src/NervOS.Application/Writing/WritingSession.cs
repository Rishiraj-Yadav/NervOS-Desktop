using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Writing;

public sealed partial class WritingSession(IWritingStore store, ICredentials credentials, ICloud cloud, ILocalModels? local = null, IDocuments? documents = null)
{
    private readonly object gate = new();
    private Review? pending;
    private long change;

    public Connection? Connection { get; private set; }
    public bool Connected { get; private set; }

    public Failure Restore()
    {
        lock (gate)
        {
            Connected = false;
            LocalOnly = store.LocalOnly();
            ReloadProfiles();
            Connection = store.Current();
            return RestoreCloudAccess();
        }
    }

    private Failure RestoreCloudAccess()
    {
        Connected = false;
        if (Connection == null || LocalOnly) return Failure.None;
        try
        {
            Connected = Destination.Supported.Contains(Connection.Target) &&
                !string.IsNullOrEmpty(credentials.Read(Connection));
            return Connected ? Failure.None : Failure.MissingKey;
        }
        catch (CredentialException) { return Failure.Credentials; }
    }

    public Task<Failure> TestExistingAsync(Destination target, CancellationToken token)
    {
        lock (gate)
        {
            if (LocalOnly || store.LocalOnly()) return Task.FromResult(Failure.LocalOnly);
            if (!Connected || Connection == null || target.Provider != Connection.Target.Provider ||
                store.Current() != Connection) return Task.FromResult(Failure.Stale);
            try
            {
                var key = credentials.Read(Connection);
                if (string.IsNullOrEmpty(key)) return Task.FromResult(Failure.MissingKey);
                return ConnectAsync(target, key, Connection.Remember, token);
            }
            catch (CredentialException)
            {
                Connected = false;
                return Task.FromResult(Failure.Credentials);
            }
        }
    }

    public async Task<Failure> ConnectAsync(Destination target, string key, bool remember, CancellationToken token)
    {
        long attempt;
        Task<Failure> probe;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        lock (gate)
        {
            if (LocalOnly || store.LocalOnly()) return Failure.LocalOnly;
            pending = null;
            attempt = ++change;
            if (string.IsNullOrWhiteSpace(key)) return Failure.MissingKey;
            if (key.Length > 2048 || key.Any(c => c < 33 || c > 126)) return Failure.AccessDenied;
            if (!Destination.Supported.Contains(target)) return Failure.ModelUnavailable;
            testing?.Cancel();
            probe = cloud.TestAsync(key, target, cancellation.Token);
            testing = cancellation;
        }

        Failure failure;
        try { failure = await probe.ConfigureAwait(false); }
        catch (OperationCanceledException) { return Failure.Cancelled; }
        finally { lock (gate) { if (testing == cancellation) testing = null; } }
        if (failure != Failure.None) return failure;
        lock (gate)
        {
            if (cancellation.IsCancellationRequested || attempt != change || LocalOnly) return Failure.Cancelled;
            var next = new Connection(Guid.NewGuid(), target, remember);
            var previous = Connection;
            try
            {
                credentials.Put(next, key);
                try { store.SetConnection(next); }
                catch (StorageException)
                {
                    credentials.Forget(next);
                    return Failure.Storage;
                }
                Invalidate();
                Connection = next;
                Connected = true;
                if (previous != null) credentials.Forget(previous);
                return Failure.None;
            }
            catch (CredentialException) { return Failure.Credentials; }
        }
    }

    public void Disconnect()
    {
        lock (gate)
        {
            ++change;
            Invalidate();
            Connected = false;
            if (Connection != null) credentials.Forget(Connection);
            store.SetConnection(null);
            Connection = null;
        }
    }

    private void Invalidate()
    {
        pending = null;
        RevokeWhere(w => !w.Review.Connection.Target.Local);
    }

    public Review? Prepare(string text, AgentProfile? agent = null, Destination? target = null, Template template = Template.Writing, string? sourceName = null, bool concise = false)
    {
        lock (gate)
        {
            pending = null;
            target = agent?.Target ?? target ?? Connection?.Target;
            if (sourceName != null && agent is { AllowDocuments: false }) return null;
            if (target == null || !CanUse(target) || (agent != null && (!Profiles.Contains(agent) || !agent.Enabled))
                || stopping || string.IsNullOrWhiteSpace(text)
                || text.Length > Review.MaxCharacters) return null;
            var destination = target.Local ? new Connection(localRevision, target, false) : Connection!;
            return pending = new Review(destination, text, agent, template, sourceName, concise);
        }
    }

    public void Discard()
    {
        lock (gate) pending = null;
    }

    private readonly HashSet<Guid> documentResults = [];

    public DocumentInput ReadDocument(string path) =>
        documents?.Read(path) ?? throw new DocumentException("Document support is unavailable.");

    public ExportState Export(string path, string output, Entry? saved, bool confirmed)
    {
        bool requireNew;
        lock (gate) requireNew = saved?.SourceName != null && !documentResults.Contains(saved.Id);
        return documents?.Export(path, output, confirmed, requireNew) ?? ExportState.Failed;
    }

    public List<Entry> History()
    {
        var items = store.History();
        var queued = items.Where(e => e.Stage == Stage.Queued).OrderBy(e => e.QueueOrder)
            .Select((e, i) => e with { Position = i + 1 });
        return [.. items.Where(e => e.Stage is Stage.Running or Stage.Cancelling), .. queued, .. items.Where(e => e.Finished)];
    }

    public List<TaskEvent> Events(Guid id) => store.Events(id);
    public DesktopOptions Options() => store.Options();
    public void SetOptions(DesktopOptions options) => store.SetOptions(options);
    public string? ReadResult(Guid id) => store.Result(id);

    public void Delete(Guid id, bool includeHistory, bool confirmed)
    {
        if (confirmed) store.Delete(id, includeHistory);
    }
}
