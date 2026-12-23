using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Engine;

public enum RunStage { Review, Active, Stopping, Stopped, Completed }

public sealed record StepRun(Guid Id, Template Template, Connection Connection, IReadOnlyList<AgentStep> Plan,
    int Index, RunStage Stage, Review? Pending, Guid? ActiveTask, IReadOnlyList<Guid> Results, Failure Failure)
{
    public bool Finished => Stage is RunStage.Completed or RunStage.Stopped;
    public override string ToString() => $"{Id} · {Index} · {Stage}";
}

public interface IStepRunner
{
    StepRun? Current { get; }
    bool Start(Template template, Destination target, string text, string? sourceName = null, bool concise = false, string[]? instructions = null);
    Task<Reply> ApproveAsync(Guid reviewId, bool consent);
    void Stop(Guid runId);
    void Dismiss(Guid runId);
}

internal sealed partial class TaskManager : IStepRunner
{
    private StepRun? run;
    internal bool WaitingForReview(Template? template)
    {
        lock (state.Gate)
            return run is { Stage: RunStage.Review } && run.Template == template && SameConnection(run);
    }

    public StepRun? Current
    {
        get
        {
            lock (state.Gate)
            {
                if (run is { Stage: RunStage.Review } && !SameConnection(run))
                    StopWaiting(Failure.Stale);
                return run;
            }
        }
    }

    private bool SameConnection(StepRun current) =>
        !state.Stopping && models.Authority(current.Connection.Target) == current.Connection;

    public bool Start(Template template, Destination target, string text, string? sourceName = null, bool concise = false, string[]? instructions = null)
    {
        lock (state.Gate)
        {
            if (state.Stopping || run != null || !Enum.IsDefined(template) || string.IsNullOrWhiteSpace(text) ||
                text.Length > Review.MaxCharacters || models.Authority(target) is not { } connection) return false;
            var plan = instructions == null ? StepPlan.For(template, concise) : StepPlan.Custom(instructions);
            if (plan == null || instructions != null && !Review.IsPlainText(text)) return false;
            Review review;
            try { review = new(connection, text, template: template, sourceName: sourceName, step: plan[0]); }
            catch (ArgumentException) { return false; }
            run = new(Guid.NewGuid(), template, connection, plan, 0,
                RunStage.Review, review, null, Array.Empty<Guid>(), Failure.None);
            return true;
        }
    }

    public Task<Reply> ApproveAsync(Guid reviewId, bool consent)
    {
        lock (state.Gate)
        {
            if (!consent || Current is not { Stage: RunStage.Review, Pending: { } review } snapshot || review.Id != reviewId)
                return Task.FromResult(new Reply(Failure.Stale));
            var step = new StepTag(snapshot.Id, snapshot.Index + 1, snapshot.Plan[snapshot.Index].Name);
            var completion = Admit(review, review.Text, consent, step, out var admitted);
            if (admitted == null)
            {
                // Queue capacity may be restored without consuming the unsubmitted step.
                if (completion.Result.Failure != Failure.QueueFull) StopWaiting(completion.Result.Failure);
            }
            else run = snapshot with { Stage = RunStage.Active, Pending = null, ActiveTask = admitted };
            return completion;
        }
    }

    // Called by the single consumer after storage settles, before publishing completion.
    private void Advance(Work work, Reply reply)
    {
        if (run is not { } current || current.ActiveTask != work.Id) return;
        if (reply.Failure != Failure.None || reply.Text == null)
        {
            StopWaiting(reply.Failure);
            return;
        }
        var next = current.Index + 1;
        run = current with { ActiveTask = null, Results = Array.AsReadOnly<Guid>([.. current.Results, work.Id]) };
        if (next == current.Plan.Count)
        {
            run = run with { Stage = RunStage.Completed };
            return;
        }
        if (!SameConnection(current)) { StopWaiting(Failure.Stale); return; }
        if (reply.Text.Length > Review.MaxCharacters) { StopWaiting(Failure.Limit); return; }
        if (current.Plan[next].Custom && !Review.IsPlainText(reply.Text)) { StopWaiting(Failure.Malformed); return; }
        var review = new Review(current.Connection, reply.Text, template: current.Template,
            sourceName: work.Review.SourceName, step: current.Plan[next]);
        run = run with { Stage = RunStage.Review, Pending = review, Index = next };
    }

    private void StopWaiting(Failure failure)
    {
        if (run != null) run = run with { Pending = null, ActiveTask = null, Stage = RunStage.Stopped, Failure = failure };
    }

    public void Stop(Guid runId)
    {
        lock (state.Gate)
        {
            if (run == null || run.Id != runId || run.Finished) return;
            if (run.ActiveTask is not Guid task) { StopWaiting(Failure.Cancelled); return; }
            run = run with { Stage = RunStage.Stopping };
            RevokeWhere(w => w.Id == task);
        }
    }

    internal void ResultDeleted(Guid task)
    {
        if (run is { Stage: RunStage.Review } && run.Results.LastOrDefault() == task)
            StopWaiting(Failure.Stale);
    }

    private void InterruptSteps()
    {
        if (run is { Stage: RunStage.Review }) StopWaiting(Failure.Cancelled);
        if (run?.Plan[0].Custom == true)
            run = run with { Plan = Array.AsReadOnly(run.Plan.Select(s => s with { Instruction = "" }).ToArray()) };
    }

    public void Dismiss(Guid runId)
    {
        lock (state.Gate)
            if (run is { Finished: true } && run.Id == runId) run = null;
    }
}
