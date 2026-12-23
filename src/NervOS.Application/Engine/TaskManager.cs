using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Engine;

internal sealed partial class TaskManager(ExecutionState state, IWritingStore store, IAgentManager agents,
    ModelManager models, IAgentHost host, Func<bool>? onBattery, Func<bool>? gaming) : ITaskManager
{
    internal volatile Limits Policy = new();
    public int Capacity => Policy.Capacity;
    private readonly HashSet<string> paused = [];
    private readonly HashSet<string> gameHolds = [];
    public bool Gaming => gaming?.Invoke() == true;
    public bool GameHoldEnabled(string key) { lock (state.Gate) return gameHolds.Contains(AgentKeys.QueueKey(key)); }
    public void HoldForGames(string key, bool enabled)
    {
        lock (state.Gate)
        {
            if (enabled) gameHolds.Add(AgentKeys.QueueKey(key));
            else gameHolds.Remove(AgentKeys.QueueKey(key));
        }
    }

    public bool OnBattery => onBattery?.Invoke() == true;
    public bool Paused(string key) { lock (state.Gate) return paused.Contains(AgentKeys.QueueKey(key)); }
    public void PauseAgent(string key, bool pause)
    {
        lock (state.Gate)
        {
            if (pause) paused.Add(AgentKeys.QueueKey(key));
            else paused.Remove(AgentKeys.QueueKey(key));
        }
    }

    internal string? HoldReason(string key, Destination? target)
    {
        lock (state.Gate)
        {
            if (paused.Contains(key)) return "Resume this agent in Task Manager";
            if (gameHolds.Contains(key) && Gaming) return "Full-screen game detected";
            if (Policy.PauseOnBattery && target?.Local == true && OnBattery) return "Waiting for AC power";
            return null;
        }
    }

    private sealed class Work(Review review)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public Review Review { get; } = review;
        public Stage Stage { get; set; } = Stage.Queued;
        public CancellationTokenSource Stop { get; } = new();
        public TaskCompletionSource<Reply> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string AgentKey => AgentKeys.For(Review.Agent, Review.Template);
        public Usage? Meter { get; set; }
        public Limits Rates { get; set; } = new();
        public bool Cancelled { get; set; }
        public bool Interrupted { get; set; }
    }

    private readonly List<Work> queue = [];
    private bool consuming;
    private volatile int activeCount;
    public int ActiveCount => activeCount;
    private readonly EngineEvents events = new();
    public event Action<EngineEvent>? Changed
    {
        add => events.Changed += value;
        remove => events.Changed -= value;
    }

    public Review? Prepare(string text, AgentProfile? agent = null, Destination? target = null, Template template = Template.Writing, string? sourceName = null, bool concise = false)
    {
        lock (state.Gate)
        {
            state.Pending = null;
            target = agent?.Target ?? target ?? models.Connection?.Target;
            if (sourceName != null && agent is { AllowDocuments: false }) return null;
            if (target == null || models.Authority(target) is not { } destination || (agent != null && (!agents.Profiles.Contains(agent) || !agent.Enabled))
                || state.Stopping || string.IsNullOrWhiteSpace(text)
                || text.Length > Review.MaxCharacters) return null;
            return state.Pending = new Review(destination, text, agent, template, sourceName, concise);
        }
    }

    public void Discard()
    {
        lock (state.Gate) state.Pending = null;
    }

    public Task<Reply> SubmitAsync(Review review, string currentText, bool consent)
    {
        lock (state.Gate)
        {
            var duplicate = queue.Find(w => w.Review.Id == review.Id);
            if (duplicate != null) return duplicate.Completion.Task;
            if (state.Pending != review) return Task.FromResult(new Reply(Failure.Stale));
            state.Pending = null;
            return Admit(review, currentText, consent, null, out _);
        }
    }

    // Both ordinary reviews and guided steps claim their own authorization under Gate.
    private Task<Reply> Admit(Review review, string currentText, bool consent, StepTag? step, out Guid? admitted)
    {
        admitted = null;
        var authority = models.Authority(review.Connection.Target);
        if (state.Stopping || !review.Matches(authority, currentText, consent))
            return Task.FromResult(new Reply(Failure.Stale));
        if (queue.Count + (state.AppWork == null ? 0 : 1) >= Capacity) return Task.FromResult(new Reply(Failure.QueueFull));

        var work = new Work(review);
        try { store.Begin(work.Id, review.Id, review.Connection, review.Agent, review.Template, step); }
        catch (StorageException)
        {
            work.Stop.Dispose();
            return Task.FromResult(new Reply(Failure.Storage));
        }
        admitted = work.Id;
        queue.Add(work);
        activeCount = queue.Count;
        if (!consuming)
        {
            consuming = true;
            _ = Task.Run(ConsumeAsync);
        }
        events.Publish(new(work.Id, Stage.Queued, Failure.None, activeCount));
        return work.Completion.Task;
    }

    private async Task ConsumeAsync()
    {
        while (true)
        {
            Work? work;
            Task<Reply>? request = null;
            lock (state.Gate)
            {
                if (queue.Count == 0)
                {
                    consuming = false;
                    return;
                }
                work = state.AppWork != null ? null : queue.Find(w => HoldReason(w.AgentKey, w.Review.Connection.Target) == null);
                try { if (work != null) request = Dispatch(work); }
                catch (StorageException) { Complete(work!, new(Failure.Storage)); continue; }
                catch (Exception) { Complete(work!, new(Failure.Uncertain)); continue; }
            }

            if (work == null || request == null)
            {
                await Task.Delay(1000).ConfigureAwait(false);
                continue;
            }
            Reply response;
            try { response = await request.ConfigureAwait(false); }
            catch (OperationCanceledException) { response = new(Failure.Timeout); }
            catch (Exception) { response = new(Failure.Uncertain); }
            lock (state.Gate) Complete(work, response);
        }
    }

    // Admission to the adapter and all authority changes share the same gate.
    private Task<Reply> Dispatch(Work work)
    {
        var review = work.Review;
        static Task<Reply> Reject(Failure reason) => Task.FromResult(new Reply(reason));
        if (state.Stopping) return Reject(Failure.Cancelled);
        var current = review.Agent == null ? null : store.Profiles().FirstOrDefault(a => a.Id == review.Agent.Id);
        if (!ExecutionPolicy.AllowsDispatch(review, current)) return Reject(Failure.Stale);
        var denied = models.Authorize(review.Connection, out var key);
        if (denied != Failure.None) return Reject(denied);

        var day = DateOnly.FromDateTime(DateTime.Now);
        var month = store.Month(day);
        var today = month.Where(u => u.Day == day).ToList();
        work.Rates = Policy;
        var blocked = work.Rates.Check(review, Usage.Sum(today), Usage.Sum(month));
        if (blocked != Failure.None) return Reject(blocked);
        var prior = today.SingleOrDefault(u => u.Agent == work.AgentKey) ?? new Usage(day, work.AgentKey);
        if (current != null && review.Agent != null)
        {
            // A queued review can be tightened, but editing a profile cannot lift its original caps.
            var personalMonth = Usage.Sum(month.Where(u => u.Agent == work.AgentKey));
            foreach (var options in new[] { review.Agent.Options, current.Options }.Distinct())
            {
                blocked = options.Check(review, work.Rates, prior, personalMonth);
                if (blocked != Failure.None) return Reject(blocked);
                work.Rates = work.Rates with { Seconds = options.Deadline(work.Rates.Seconds) };
            }
        }
        var meter = prior.Start(review.Connection.Target.Local);
        store.Move(work.Id, Stage.Queued, Stage.Running, usage: meter);
        work.Meter = meter;
        if (work.Rates.Seconds > 0) work.Stop.CancelAfter(TimeSpan.FromSeconds(work.Rates.Seconds));
        work.Stage = Stage.Running;
        events.Publish(new(work.Id, Stage.Running, Failure.None, activeCount));
        return host.ExecuteAsync(review, key, work.Stop.Token);
    }

    private void Complete(Work work, Reply response)
    {
        var failure = work.Interrupted ? Failure.Uncertain : work.Cancelled ? Failure.Cancelled :
            work.Stop.IsCancellationRequested ? Failure.Timeout : response.Failure;
        if (failure == Failure.None && string.IsNullOrWhiteSpace(response.Text)) failure = Failure.Empty;
        var stage = ExecutionPolicy.Outcome(failure);
        Stage? recorded = stage;
        var output = stage == Stage.Completed ? response.Text : null;
        try
        {
            store.Move(work.Id, work.Stage, stage, failure, output, work.Review.SourceName,
                response.Usage == null ? null : work.Meter?.Finish(work.Review.Connection.Target.Local, work.Rates, response.Usage));
            if (work.Review.SourceName != null && stage == Stage.Completed) state.DocumentResults.Add(work.Id);
        }
        catch (StorageException)
        {
            failure = Failure.Storage;
            recorded = work.Stage == Stage.Cancelling ? Stage.Interrupted : Stage.Failed;
            try { store.Move(work.Id, work.Stage, recorded.Value, failure); }
            catch (StorageException) { recorded = null; /* Startup reconciliation handles unfinished rows. */ }
        }
        queue.Remove(work);
        activeCount = queue.Count;
        work.Stop.Dispose();
        var reply = new Reply(failure, output, work.Id);
        Advance(work, reply);
        work.Completion.SetResult(reply);
        events.Publish(new(work.Id, recorded, failure, activeCount));
    }

    internal void Revoke(Predicate<Review> affected)
    {
        // Caller holds the shared gate while changing authority.
        if (run?.Pending is { } review && affected(review)) StopWaiting(Failure.Stale);
        RevokeWhere(work => affected(work.Review));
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
            work.Cancelled = true;
            _ = work.Stop.CancelAsync();
            events.Publish(new(work.Id, work.Stage == Stage.Cancelling ? Stage.Cancelling : null,
                work.Stage == Stage.Cancelling ? Failure.None : Failure.Storage, activeCount));
        }
    }

    public void Cancel(Guid? id = null)
    {
        lock (state.Gate) RevokeWhere(w => id == null || w.Id == id);
    }

    public void Suspend()
    {
        lock (state.Gate)
        {
            state.Pending = null;
            InterruptSteps();
            state.RevalidateTools(true);
            models.SuspendChecks();
            RevokeWhere(_ => true, interrupted: true);
        }
    }

    public async Task<bool> StopAsync(TimeSpan timeout)
    {
        state.Stopping = true;
        var drain = Task.Run(() =>
        {
            lock (state.Gate)
            {
                state.Pending = null;
                InterruptSteps();
                state.RevalidateTools(true);
                models.SuspendChecks();
                RevokeWhere(_ => true);
                return Task.WhenAll(queue.Select(w => (Task)w.Completion.Task).Append(state.AppWork ?? Task.CompletedTask));
            }
        });
        try { await drain.WaitAsync(timeout).ConfigureAwait(false); return true; }
        catch (TimeoutException) { return false; }
    }
}
