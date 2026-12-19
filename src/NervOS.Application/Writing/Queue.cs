using NervOS.Application.Ports;
using NervOS.Core.Writing;

namespace NervOS.Application.Writing;

public sealed partial class WritingSession
{
    public const int Capacity = 4;

    private sealed class Work(Review review)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public Review Review { get; } = review;
        public Stage Stage { get; set; } = Stage.Queued;
        public CancellationTokenSource Stop { get; } = new();
        public TaskCompletionSource<Reply> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Interrupted { get; set; }
    }

    private readonly List<Work> queue = [];
    private bool consuming;
    private volatile bool stopping;
    private volatile int activeCount;
    public int ActiveCount => activeCount;
    public event Action? QueueChanged;

    public Task<Reply> SubmitAsync(Review review, string currentText, bool consent)
    {
        lock (gate)
        {
            var duplicate = queue.Find(w => w.Review.Id == review.Id);
            if (duplicate != null) return duplicate.Completion.Task;
            var target = review.Connection.Target;
            var authority = target.Local ? new Connection(localRevision, target, false) : Connection;
            if (pending != review) return Task.FromResult(new Reply(Failure.Stale));
            pending = null;
            if (stopping || !CanUse(target) || !review.Matches(authority, currentText, consent))
                return Task.FromResult(new Reply(Failure.Stale));
            if (queue.Count >= Capacity) return Task.FromResult(new Reply(Failure.QueueFull));

            var work = new Work(review);
            try { store.Begin(work.Id, review.Id, review.Connection, review.Agent, review.Template); }
            catch (StorageException)
            {
                work.Stop.Dispose();
                return Task.FromResult(new Reply(Failure.Storage));
            }
            queue.Add(work);
            activeCount = queue.Count;
            if (!consuming)
            {
                consuming = true;
                _ = Task.Run(ConsumeAsync);
            }
            QueueChanged?.Invoke();
            return work.Completion.Task;
        }
    }

    private async Task ConsumeAsync()
    {
        while (true)
        {
            Work work;
            Task<Reply> request;
            lock (gate)
            {
                if (queue.Count == 0)
                {
                    consuming = false;
                    return;
                }
                work = queue[0];
                try { request = Dispatch(work); }
                catch (CredentialException) { Connected = false; Complete(work, new(Failure.Credentials)); continue; }
                catch (StorageException) { Complete(work, new(Failure.Storage)); continue; }
                catch (Exception) { Complete(work, new(Failure.Uncertain)); continue; }
            }

            Reply response;
            try { response = await request.ConfigureAwait(false); }
            catch (OperationCanceledException) { response = new(Failure.Timeout); }
            catch (Exception) { response = new(Failure.Uncertain); }
            lock (gate) Complete(work, response);
        }
    }

    // Admission to the adapter and all authority changes share the same gate.
    private Task<Reply> Dispatch(Work work)
    {
        var review = work.Review;
        var target = review.Connection.Target;
        static Task<Reply> Reject(Failure reason) => Task.FromResult(new Reply(reason));
        if (stopping) return Reject(Failure.Cancelled);
        if (review.Agent != null && !store.Profiles().Any(a => a.Id == review.Agent.Id && a.Enabled))
            return Reject(Failure.Stale);
        if (!CanUse(target)) return Reject(Failure.Stale);
        string? key = null;
        if (target.Local)
        {
            if (local == null || localRevision != review.Connection.Revision) return Reject(Failure.Stale);
        }
        else
        {
            if (LocalOnly || store.LocalOnly()) return Reject(Failure.LocalOnly);
            if (store.Current() != review.Connection) return Reject(Failure.Stale);
            key = credentials.Read(review.Connection);
            if (string.IsNullOrWhiteSpace(key)) return Reject(Failure.MissingKey);
        }
        store.Move(work.Id, Stage.Queued, Stage.Running);
        work.Stage = Stage.Running;
        QueueChanged?.Invoke();
        return target.Local ? local!.GenerateAsync(review, work.Stop.Token) : cloud.WriteAsync(key!, review, work.Stop.Token);
    }

    private void Complete(Work work, Reply response)
    {
        var failure = work.Interrupted ? Failure.Uncertain : work.Stop.IsCancellationRequested ? Failure.Cancelled : response.Failure;
        if (failure == Failure.None && string.IsNullOrWhiteSpace(response.Text)) failure = Failure.Empty;
        var stage = failure switch
        {
            Failure.None => Stage.Completed,
            Failure.Cancelled => Stage.Cancelled,
            Failure.Timeout or Failure.Uncertain or Failure.Server or Failure.Network or Failure.Malformed or Failure.Overloaded => Stage.Interrupted,
            _ => Stage.Failed
        };
        var output = stage == Stage.Completed ? response.Text : null;
        try
        {
            store.Move(work.Id, work.Stage, stage, failure, output, work.Review.SourceName);
            if (work.Review.SourceName != null && stage == Stage.Completed) documentResults.Add(work.Id);
        }
        catch (StorageException)
        {
            failure = Failure.Storage;
            try { store.Move(work.Id, work.Stage, work.Stage == Stage.Cancelling ? Stage.Interrupted : Stage.Failed, failure); }
            catch (StorageException) { /* Startup reconciliation handles unfinished rows. */ }
        }
        queue.Remove(work);
        activeCount = queue.Count;
        work.Stop.Dispose();
        work.Completion.SetResult(new(failure, output, work.Id));
        QueueChanged?.Invoke();
    }

    private void RevokeWhere(Predicate<Work> affected, bool interrupted = false)
    {
        // A provider can complete inline from its token callback. Remove every
        // affected waiter before signalling the running call.
        foreach (var work in queue.FindAll(affected).OrderBy(w => w.Stage != Stage.Queued))
        {
            work.Interrupted |= interrupted && work.Stage != Stage.Queued;
            if (work.Stop.IsCancellationRequested) continue;
            if (work.Stage == Stage.Queued)
            {
                Complete(work, new(Failure.Cancelled));
                continue;
            }
            try
            {
                store.Move(work.Id, Stage.Running, Stage.Cancelling);
                work.Stage = Stage.Cancelling;
            }
            catch (StorageException) { /* Still revoke the in-memory authority. */ }
            _ = work.Stop.CancelAsync();
            QueueChanged?.Invoke();
        }
    }

    public void Cancel(Guid? id = null)
    {
        lock (gate) RevokeWhere(w => id == null || w.Id == id);
    }

    public void Suspend()
    {
        lock (gate)
        {
            pending = null;
            testing?.Cancel();
            RevokeWhere(_ => true, interrupted: true);
        }
    }

    public async Task<bool> StopAsync(TimeSpan timeout)
    {
        stopping = true;
        var drain = Task.Run(() =>
        {
            lock (gate)
            {
                pending = null;
                testing?.Cancel();
                RevokeWhere(_ => true);
                return Task.WhenAll(queue.Select(w => w.Completion.Task));
            }
        });
        try { await drain.WaitAsync(timeout).ConfigureAwait(false); return true; }
        catch (TimeoutException) { return false; }
    }
}
