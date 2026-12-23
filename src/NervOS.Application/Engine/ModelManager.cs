using NervOS.Application.Ports;
using NervOS.Core.Writing;

namespace NervOS.Application.Engine;

internal sealed class ModelManager(ExecutionState state, IWritingStore store, ICredentials credentials,
    ICloud cloud, ILocalModels? local, Action revokeCloud) : IModelManager
{
    private CancellationTokenSource? testing;
    private CancellationTokenSource? discovering;
    private Guid localRevision;
    private long change;

    public IReadOnlyList<Destination> LocalModels { get; private set; } = [];
    public bool LocalOnly { get; private set; }

    public Connection? Connection { get; private set; }
    public bool Connected { get; private set; }

    internal Failure Restore()
    {
        LocalOnly = store.LocalOnly();
        Connection = store.Current();
        return RestoreCloudAccess();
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
        lock (state.Gate)
        {
            if (state.Stopping) return Task.FromResult(Failure.Cancelled);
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
        lock (state.Gate)
        {
            if (LocalOnly || store.LocalOnly()) return Failure.LocalOnly;
            if (state.Stopping) return Failure.Cancelled;
            state.Pending = null;
            attempt = ++change;
            if (string.IsNullOrWhiteSpace(key)) return Failure.MissingKey;
            if (key.Length > 2048 || key.Any(c => c < 33 || c > 126)) return Failure.AccessDenied;
            if (!Destination.Supported.Contains(target)) return Failure.ModelUnavailable;
            _ = testing?.CancelAsync();
            probe = cloud.TestAsync(key, target, cancellation.Token);
            testing = cancellation;
        }

        Failure failure;
        try { failure = await probe.ConfigureAwait(false); }
        catch (OperationCanceledException) { return Failure.Cancelled; }
        finally { lock (state.Gate) { if (testing == cancellation) testing = null; } }
        if (failure != Failure.None) return failure;
        lock (state.Gate)
        {
            if (cancellation.IsCancellationRequested || attempt != change || LocalOnly || state.Stopping) return Failure.Cancelled;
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
        lock (state.Gate)
        {
            ++change;
            _ = testing?.CancelAsync();
            Invalidate();
            Connected = false;
            if (Connection != null) credentials.Forget(Connection);
            store.SetConnection(null);
            Connection = null;
        }
    }

    private void Invalidate()
    {
        state.Pending = null;
        revokeCloud();
    }

    public Failure SetLocalOnly(bool enabled)
    {
        lock (state.Gate)
        {
            ++change;
            state.Pending = null;
            if (enabled)
            {
                LocalOnly = true;
                Connected = false;
                _ = testing?.CancelAsync();
                revokeCloud();
            }
            // If saving fails, the current session remains restricted.
            store.SetLocalOnly(enabled);
            LocalOnly = enabled;
            return RestoreCloudAccess();
        }
    }

    public async Task<Failure> DiscoverAsync(CancellationToken token)
    {
        using var check = CancellationTokenSource.CreateLinkedTokenSource(token);
        lock (state.Gate)
        {
            if (state.Stopping) return Failure.Cancelled;
            state.Pending = null;
            LocalModels = [];
            if (local == null) return Failure.LocalUnavailable;
            _ = discovering?.CancelAsync();
            discovering = check;
        }

        try
        {
            var catalog = await local.DiscoverAsync(check.Token).ConfigureAwait(false);
            lock (state.Gate)
            {
                if (state.Stopping || discovering != check || check.IsCancellationRequested) return Failure.Cancelled;
                if (catalog.Failure != Failure.None) return catalog.Failure;
                LocalModels = catalog.Models.Where(m => m.Local && m.IsSupported).Distinct().ToList().AsReadOnly();
                localRevision = Guid.NewGuid();
                return LocalModels.Count == 0 ? Failure.NoModels : Failure.None;
            }
        }
        catch (OperationCanceledException) { return Failure.Cancelled; }
        finally { lock (state.Gate) { if (discovering == check) discovering = null; } }
    }

    public bool CanUse(Destination target) => target.Local
        ? LocalModels.Contains(target)
        : !LocalOnly && Connected && Connection?.Target == target;

    internal void SuspendChecks()
    {
        ++change;
        _ = discovering?.CancelAsync();
        _ = testing?.CancelAsync();
    }

    internal Connection? Authority(Destination target) =>
        !CanUse(target) ? null : target.Local ? new Connection(localRevision, target, false) : Connection;

    // Credentials stay inside Application and the selected provider adapter.
    internal Failure Authorize(Connection reviewed, out string? key)
    {
        key = null;
        if (reviewed != Authority(reviewed.Target)) return Failure.Stale;
        if (reviewed.Target.Local) return local == null ? Failure.Stale : Failure.None;
        if (LocalOnly || store.LocalOnly()) return Failure.LocalOnly;
        if (store.Current() != reviewed) return Failure.Stale;
        try { key = credentials.Read(reviewed); }
        catch (CredentialException) { Connected = false; return Failure.Credentials; }
        return string.IsNullOrWhiteSpace(key) ? Failure.MissingKey : Failure.None;
    }
}
