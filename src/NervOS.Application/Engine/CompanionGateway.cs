using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Engine;

public interface ICompanionGateway
{
    CompanionInfo? Candidate { get; }
    CompanionInfo? Paired { get; }
    bool Running { get; }
    CompanionInfo? Offline { get; }
    bool CheckOffline();
    Guid? CancellableTask { get; }
    bool Cancelling { get; }
    Task<bool> CancelAsync(Guid localId);
    Task<bool> TestAsync(string address);
    Task<bool> TestRemoteAsync(string address, bool networkConsent);
    DateTimeOffset? RemoteExpiry { get; }
    Task<bool> PairAsync(Guid session, string code);
    CompanionReview? Prepare(string text);
    void Discard();
    Task<Reply> SendAsync(CompanionReview review, string text, bool consent, IProgress<int>? progress = null);
    void Disconnect();
}

internal sealed class CompanionGateway(ExecutionState state, IModelManager models, TaskManager tasks,
    IWritingStore store, ICompanionClient? client, TimeProvider clock) : ICompanionGateway
{
    private readonly object gate = state.Gate;
    private ICompanionChannel? channel;
    private CompanionInfo? candidate, paired, offline;
    private Guid? cancellable, runningId;
    private Task? cancelWrite;
    public CompanionInfo? Offline { get { lock (gate) return offline; } }
    public Guid? CancellableTask { get { lock (gate) return cancelWrite == null ? cancellable : null; } }
    public bool Cancelling { get { lock (gate) return cancelWrite != null; } }

    private ITimer? lease;
    private long pairedAt;
    private bool expiredNotice;
    private DateTimeOffset? remoteExpiry;
    public DateTimeOffset? RemoteExpiry { get { lock (gate) return remoteExpiry; } }

    private bool GrantExpired => paired?.Address.Remote == true &&
        (clock.GetElapsedTime(pairedAt) >= CompanionInfo.RemoteLifetime || clock.GetUtcNow() >= remoteExpiry);

    private void ExpireRemote()
    {
        var prior = paired;
        Disconnect();
        offline = prior;
        expiredNotice = true;
    }

    private void ArmTimeout(CompanionInfo app, bool challenge)
    {
        if (!app.Address.Remote) return;
        lease?.Dispose();
        lease = clock.CreateTimer(_ =>
        {
            lock (gate)
            {
                if (challenge ? candidate == app : paired == app) ExpireRemote();
            }
        }, null, challenge ? TimeSpan.FromMinutes(2) : CompanionInfo.RemoteLifetime, Timeout.InfiniteTimeSpan);
    }

    public bool CheckOffline()
    {
        lock (gate)
        {
            if (GrantExpired || candidate?.Address.Remote == true && Expired) ExpireRemote();
            if (expiredNotice) { expiredNotice = false; return true; }
            if (operation != null || paired == null || channel?.IdleEnded != true) return false;
            var prior = paired;
            Disconnect();
            offline = prior;
            return true;
        }
    }

    public async Task<bool> CancelAsync(Guid localId)
    {
        Task sent;
        lock (gate)
        {
            if (!Allowed || paired is not { SupportsCancel: true } app || channel == null || operation == null ||
                localId != cancellable || runningId == null || cancelWrite != null) return false;
            try { cancelWrite = sent = channel.SendAsync(app.Session, "cancel", runningId, null, operation.Token); }
            catch (Exception) { Disconnect(); return false; }
        }
        try { await sent.ConfigureAwait(false); return true; }
        catch (Exception)
        {
            lock (gate) if (sent == cancelWrite) Disconnect();
            return false;
        }
    }
    private CompanionReview? pending;
    private CancellationTokenSource? operation;
    private long issued;
    private bool Allowed => !state.Stopping && !models.LocalOnly && !GrantExpired;
    private bool Expired => clock.GetElapsedTime(issued) >= TimeSpan.FromMinutes(2);
    public CompanionInfo? Candidate { get { lock (gate) return candidate; } }
    public CompanionInfo? Paired { get { lock (gate) { if (GrantExpired) ExpireRemote(); return paired; } } }
    public bool Running => state.AppWork != null;

    public void Disconnect()
    {
        lock (gate)
        {
            lease?.Dispose();
            lease = null;
            remoteExpiry = null;
            expiredNotice = false;
            candidate = paired = offline = null;
            cancellable = null;
            pending = null;
            if (operation != null) _ = operation.CancelAsync();
            channel?.Dispose();
            channel = null;
        }
    }

    private static bool Matches(AppFrame frame, CompanionInfo app) =>
        frame.Version == 1 && frame.Session == app.Session && frame.Name == app.Name && frame.Scope == app.Capabilities;

    private static bool Control(AppFrame frame, CompanionInfo app, string kind, Guid? id = null) =>
        Matches(frame, app) && frame.Kind == kind && frame.TaskId == id && frame.Sequence == 0 &&
        frame.Percent == 0 && frame.Result == null;

    public Task<bool> TestAsync(string address) => TestTargetAsync(CompanionAddress.Parse(address));

    public Task<bool> TestRemoteAsync(string address, bool networkConsent) =>
        TestTargetAsync(networkConsent ? CompanionAddress.ParseRemote(address) : null);

    private async Task<bool> TestTargetAsync(CompanionAddress? target)
    {
        if (target == null || client == null || store is not IConnectedStore) return false;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var id = Guid.NewGuid();
        lock (gate)
        {
            if (!Allowed || operation != null || paired != null) return false;
            Disconnect();
            operation = timeout;
        }
        ICompanionChannel? opened = null;
        try
        {
            Task<ICompanionChannel> opening;
            lock (gate)
            {
                if (!Allowed || timeout.IsCancellationRequested) return false;
                opening = client.OpenAsync(target, timeout.Token);
            }
            opened = await opening.ConfigureAwait(false);
            Task probe;
            lock (gate)
            {
                if (!Allowed || timeout.IsCancellationRequested) return false;
                probe = opened.SendAsync(id, "test", null, null, timeout.Token);
            }
            await probe.ConfigureAwait(false);
            var hello = await opened.ReceiveAsync(timeout.Token).ConfigureAwait(false);
            var app = new CompanionInfo(target, id, hello.Name, hello.Scope == CompanionInfo.CancelScope);
            lock (gate)
            {
                if (!Allowed || timeout.IsCancellationRequested || !Control(hello, app, "challenge") ||
                    !CompanionInfo.ValidName(app.Name)) return false;
                candidate = app;
                ArmTimeout(app, true);
                issued = clock.GetTimestamp();
                channel = opened;
                opened = null;
                return true;
            }
        }
        catch (Exception) { return false; }
        finally { opened?.Dispose(); lock (gate) operation = null; }
    }

    public async Task<bool> PairAsync(Guid session, string code)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        CompanionInfo app;
        ICompanionChannel socket;
        lock (gate)
        {
            if (!Allowed || operation != null || candidate == null || candidate.Session != session || channel == null) return false;
            if (Expired || !candidate.AcceptsCode(code)) { Disconnect(); return false; }
            app = candidate;
            socket = channel;
            candidate = null;
            operation = timeout;
        }
        try
        {
            Task pairing;
            lock (gate)
            {
                if (!Allowed || channel != socket || Expired || timeout.IsCancellationRequested) return false;
                pairing = socket.SendAsync(session, "pair", null, code, timeout.Token);
            }
            code = "";
            await pairing.ConfigureAwait(false);
            var reply = await socket.ReceiveAsync(timeout.Token).ConfigureAwait(false);
            lock (gate)
            {
                if (!Allowed || channel != socket || timeout.IsCancellationRequested || Expired || !Control(reply, app, "paired")) return false;
                paired = app;
                if (app.Address.Remote)
                {
                    pairedAt = clock.GetTimestamp();
                    remoteExpiry = clock.GetUtcNow() + CompanionInfo.RemoteLifetime;
                    ArmTimeout(app, false);
                }
                return true;
            }
        }
        catch (Exception) { return false; }
        finally
        {
            lock (gate)
            {
                operation = null;
                if (paired == null) Disconnect();
            }
        }
    }

    public void Discard() { lock (gate) pending = null; }

    public CompanionReview? Prepare(string text)
    {
        lock (gate)
        {
            pending = null;
            if (!Allowed || operation != null || paired == null || !CompanionInfo.ValidText(text, 4000)) return null;
            issued = clock.GetTimestamp();
            return pending = new(Guid.NewGuid(), paired, text);
        }
    }

    public async Task<Reply> SendAsync(CompanionReview review, string text, bool consent, IProgress<int>? progress = null)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var local = Guid.NewGuid();
        var external = Guid.NewGuid();
        var app = review.App;
        ICompanionChannel socket;
        lock (gate)
        {
            if (pending != review) return new(Failure.Stale);
            pending = null;
            if (!Allowed || paired != app || !consent || review.Text != text || Expired ||
                operation != null || channel == null || store is not IConnectedStore) return new(Failure.Stale);
            if (tasks.ActiveCount != 0) return new(Failure.QueueFull);
            state.AppWork = completion.Task;
            socket = channel;
            operation = timeout;
        }
        var admitted = false;
        var failure = Failure.Unavailable;
        string? result = null;
        try
        {
            Task check;
            lock (gate)
            {
                if (!Allowed || paired != app || Expired || timeout.IsCancellationRequested || socket.IdleEnded)
                    throw new OperationCanceledException();
                check = socket.SendAsync(app.Session, "check", external, null, timeout.Token);
            }
            await check.ConfigureAwait(false);
            var ready = await socket.ReceiveAsync(timeout.Token).ConfigureAwait(false);
            Task send;
            lock (gate)
            {
                if (!Allowed || paired != app || Expired || timeout.IsCancellationRequested || !Control(ready, app, "ready", external))
                    throw new InvalidDataException();
                ((IConnectedStore)store).BeginConnected(local, review.Id, app.Session, external, app.DisplayName, app.Address.Identity);
                admitted = true;
                if (!Allowed || paired != app || timeout.IsCancellationRequested || Expired)
                    throw new OperationCanceledException();
                var seconds = tasks.Policy.Seconds;
                timeout.CancelAfter(TimeSpan.FromSeconds(seconds is > 0 and < 120 ? seconds : 120));
                send = socket.SendAsync(app.Session, "submit", external, text, timeout.Token);
            }
            progress?.Report(-1);
            await send.ConfigureAwait(false);
            var percent = 0;
            for (var seq = 1; seq <= 102; seq++)
            {
                var frame = await socket.ReceiveAsync(timeout.Token).ConfigureAwait(false);
                lock (gate)
                    if (!Allowed || paired != app || timeout.IsCancellationRequested) throw new OperationCanceledException();
                if (!Matches(frame, app) || frame.TaskId != external || frame.Sequence != seq) throw new InvalidDataException();
                if (seq == 1 && frame is { Kind: "accepted", Percent: 0, Result: null })
                {
                    lock (gate)
                    {
                        if (paired == app && app.SupportsCancel)
                        {
                            runningId = external;
                            cancellable = local;
                        }
                    }
                    progress?.Report(0);
                }
                else if (seq > 1 && frame is { Kind: "cancelled", Percent: 0, Result: null })
                {
                    lock (gate)
                    {
                        if (cancelWrite == null || !app.SupportsCancel) throw new InvalidDataException();
                        failure = Failure.Cancelled;
                    }
                    break;
                }
                else if (seq > 1 && frame is { Kind: "progress", Result: null, Percent: < 100 } && frame.Percent > percent)
                    progress?.Report(percent = frame.Percent);
                else if (seq > 1 && frame is { Kind: "completed", Percent: 100, Result: { } output } && CompanionInfo.ValidText(output, 32000))
                {
                    result = output;
                    failure = Failure.None;
                    break;
                }
                else if (frame is { Kind: "failed", Percent: 0, Result: null }) { failure = Failure.Refused; break; }
                else throw new InvalidDataException();
            }
        }
        catch (StorageException) { failure = Failure.Storage; }
        catch (Exception) { failure = admitted ? Failure.Uncertain : Failure.Unavailable; }

        Task? cancellation;
        lock (gate)
        {
            cancellable = runningId = null;
            cancellation = cancelWrite;
        }
        if (cancellation != null)
        {
            try { await cancellation.ConfigureAwait(false); }
            catch (Exception) { failure = Failure.Uncertain; result = null; }
        }
        lock (gate)
        {
            try
            {
                if (admitted)
                {
                    if (!Allowed || paired != app || timeout.IsCancellationRequested || failure == Failure.Unavailable)
                    {
                        failure = Failure.Uncertain;
                        result = null;
                    }
                    store.Move(local, Stage.Running, ExecutionPolicy.Outcome(failure), failure, result);
                }
            }
            catch (StorageException)
            {
                failure = Failure.Storage;
                result = null;
                try { store.Move(local, Stage.Running, Stage.Interrupted, Failure.Storage); }
                catch (StorageException) { /* Startup reconciles any remaining running row. */ }
            }
            finally
            {
                operation = null;
                cancelWrite = null;
                if (failure is not (Failure.None or Failure.Refused or Failure.Cancelled))
                {
                    var prior = paired ?? offline;
                    Disconnect();
                    offline = prior;
                }
                state.AppWork = null;
                completion.TrySetResult();
            }
        }
        return new(failure, result, admitted ? local : null);
    }
}
