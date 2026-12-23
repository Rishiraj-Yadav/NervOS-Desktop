using System.Threading.Channels;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Security;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed partial class QueueTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("NervOS-queue-").FullName;
    private readonly BarrierCloud cloud = new();
    private readonly AgentEngine session;
    private readonly WritingStore store;
    private static readonly Destination Model = Destination.Supported[0];
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(8);

    private sealed record Call(string Input, CancellationToken Token)
    {
        public TaskCompletionSource<Reply> Response { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Finish() => Response.SetResult(new(Failure.None, "Synthetic result"));
    }

    private sealed class BarrierCloud : ICloud
    {
        private readonly Channel<Call> calls = Channel.CreateUnbounded<Call>();
        public int Submissions, Peak, Active;
        public Task<Failure> TestAsync(string key, Destination target, CancellationToken token) => Task.FromResult(Failure.None);
        public async Task<Reply> WriteAsync(string key, Review review, CancellationToken token)
        {
            Interlocked.Increment(ref Submissions);
            Peak = Math.Max(Peak, Interlocked.Increment(ref Active));
            var call = new Call(review.Text, token);
            calls.Writer.TryWrite(call);
            try { return await call.Response.Task.WaitAsync(Wait); }
            finally { Interlocked.Decrement(ref Active); }
        }
        public Task<Call> Next() => calls.Reader.ReadAsync().AsTask().WaitAsync(Wait);
    }

    public QueueTests()
    {
        new SqlitePreferences(root).Open();
        store = new WritingStore(root);
        session = new AgentEngine(store, new WindowsCredentials(root), cloud, organizer: new NervOS.Infrastructure.Documents.LocalDocuments(root));
        session.Restore();
    }

    private async Task Connect() => Assert.Equal(Failure.None, await session.Models.ConnectAsync(Model, "synthetic", false, default));
    private Task<Reply> Submit(string text, AgentProfile? agent = null) =>
        session.Tasks.SubmitAsync(session.Tasks.Prepare(text, agent)!, text, true);

    private sealed class InlineCancellation : ICloud
    {
        public int Calls;
        public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<Failure> TestAsync(string key, Destination target, CancellationToken token) => Task.FromResult(Failure.None);
        public Task<Reply> WriteAsync(string key, Review review, CancellationToken token)
        {
            Calls++;
            var pending = new TaskCompletionSource<Reply>();
            token.Register(() => pending.TrySetCanceled());
            Started.SetResult();
            return pending.Task;
        }
    }

    [Fact]
    public async Task InlineCancellationCannotDispatchAnotherWaitingRequest()
    {
        var inline = new InlineCancellation();
        var other = new AgentEngine(store, new WindowsCredentials(root), inline);
        await other.Models.ConnectAsync(Model, "synthetic", false, default);
        var first = other.Tasks.SubmitAsync(other.Tasks.Prepare("one")!, "one", true);
        await inline.Started.Task.WaitAsync(Wait);
        var second = other.Tasks.SubmitAsync(other.Tasks.Prepare("two")!, "two", true);
        other.Tasks.Cancel();
        Assert.Equal(1, inline.Calls);
        Assert.Equal(Failure.Cancelled, (await first).Failure);
        Assert.Equal(Failure.Cancelled, (await second).Failure);
    }

    [Fact]
    public async Task BoundedFifoFiltersAndWaitingCancellation()
    {
        await Connect();
        var vm = new WritingViewModel(session);
        await vm.InitializeAsync();
        var profile = session.Agents.SaveProfile(null, "Reviewer", "", "Review", Model);
        var first = Submit("one");
        var running = await cloud.Next();
        var second = Submit("two", profile);
        var third = Submit("three");
        var fourth = Submit("four");
        Assert.Equal(Failure.QueueFull, (await Submit("overflow")).Failure);
        await vm.Reload();
        Assert.True(vm.Full);
        Assert.Contains("full", vm.QueueSummary);
        Assert.Equal(4, vm.History.Count);
        vm.StageFilter = "Queued";
        Assert.Equal([1, 2, 3], vm.Filtered.Select(e => e.Position));
        var cancel = vm.Filtered.ElementAt(1);
        vm.AgentFilter = "Reviewer";
        Assert.Equal(1, Assert.Single(vm.Filtered).Position);
        await vm.CancelAsync(cancel.Id);
        Assert.Equal(Failure.Cancelled, (await third).Failure);
        Assert.Equal([Stage.Queued, Stage.Cancelled], store.Events(cancel.Id).Select(e => e.Stage));
        Assert.False(vm.Full);
        Assert.Equal(1, cloud.Submissions);
        running.Finish();
        Assert.Equal(Failure.None, (await first).Failure);
        var next = await cloud.Next();
        Assert.Equal("two", next.Input);
        next.Finish();
        var last = await cloud.Next();
        Assert.Equal("four", last.Input);
        last.Finish();
        await Task.WhenAll(second, fourth);
        Assert.Equal(1, cloud.Peak);
        Assert.Equal(3, cloud.Submissions);
        Assert.Equal(0, session.Tasks.ActiveCount);
        await vm.Reload();
        await vm.InspectAsync(vm.Results.First());
        Assert.Contains("Completed", vm.Timeline);
        vm.Again(vm.Results.First());
        Assert.Empty(vm.Draft);
        Assert.False(vm.CanSubmit);
        Assert.Equal(3, cloud.Submissions);
    }

    [Theory]
    [InlineData("disconnect")]
    [InlineData("replace")]
    [InlineData("privacy")]
    [InlineData("disable")]
    [InlineData("remove")]
    public async Task RevocationCancelsQueuedAndRejectsLateRunningOutput(string operation)
    {
        await Connect();
        var profile = session.Agents.SaveProfile(null, "Reviewer", "", "Review", Model);
        var first = Submit("one", profile);
        var call = await cloud.Next();
        var second = Submit("two", profile);
        switch (operation)
        {
            case "disconnect": session.Models.Disconnect(); break;
            case "replace": await Connect(); break;
            case "privacy": session.Models.SetLocalOnly(true); break;
            case "disable": session.Agents.SetEnabled(profile, false); break;
            case "remove": session.Agents.Remove(profile); break;
        }
        Assert.True(call.Token.IsCancellationRequested);
        Assert.Equal(Failure.Cancelled, (await second.WaitAsync(Wait)).Failure);
        Assert.Single(store.History(), t => t.Stage == Stage.Cancelling);
        call.Finish();
        var cancelled = await first;
        Assert.Equal(Failure.Cancelled, cancelled.Failure);
        Assert.Equal([Stage.Queued, Stage.Running, Stage.Cancelling, Stage.Cancelled],
            store.Events(cancelled.TaskId!.Value).Select(e => e.Stage));
        Assert.All(store.History(), e => Assert.False(e.HasResult));
        Assert.Equal(1, cloud.Submissions);
    }

    [Fact]
    public async Task CancellationArrivingDuringFinalCommitCannotReverseIt()
    {
        using var release = new ManualResetEventSlim();
        var saving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barrier = new CommitBarrier(store, () =>
        {
            saving.SetResult();
            if (!release.Wait(Wait)) throw new StorageException();
        });
        var writer = new AgentEngine(barrier, new WindowsCredentials(root), cloud);
        await writer.Models.ConnectAsync(Model, "synthetic", false, default);
        var task = writer.Tasks.SubmitAsync(writer.Tasks.Prepare("one")!, "one", true);
        (await cloud.Next()).Finish();
        await saving.Task.WaitAsync(Wait);
        var attempted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancel = Task.Run(() =>
        {
            attempted.SetResult();
            writer.Tasks.Cancel();
        });
        await attempted.Task.WaitAsync(Wait);
        Assert.False(cancel.IsCompleted);
        release.Set();
        await cancel.WaitAsync(Wait);
        Assert.Equal(Failure.None, (await task).Failure);
        var saved = Assert.Single(store.History());
        Assert.Equal(Stage.Completed, saved.Stage);
        Assert.Equal("Synthetic result", store.Result(saved.Id));
        Assert.Equal(3, store.Events(saved.Id).Count);
    }

    private sealed class CommitBarrier(IWritingStore inner, Action beforeCommit) : IWritingStore
    {
        public Limits Limits() => inner.Limits();
        public void SetLimits(Limits value) => inner.SetLimits(value);
        public List<Usage> Month(DateOnly day) => inner.Month(day);
        public void Move(Guid id, Stage from, Stage to, Failure failure, string? result, string? sourceName, Usage? usage = null)
        {
            if (to == Stage.Completed) beforeCommit();
            inner.Move(id, from, to, failure, result, sourceName, usage);
        }
        public void Begin(Guid id, Guid reviewId, Connection connection, AgentProfile? agent, Template template, StepTag? step = null) =>
            inner.Begin(id, reviewId, connection, agent, template, step);
        public Connection? Current() => inner.Current();
        public void SetConnection(Connection? value) => inner.SetConnection(value);
        public bool LocalOnly() => inner.LocalOnly();
        public void SetLocalOnly(bool enabled) => inner.SetLocalOnly(enabled);
        public DesktopOptions Options() => inner.Options();
        public void SetOptions(DesktopOptions options) => inner.SetOptions(options);
        public List<TaskEvent> Events(Guid id) => inner.Events(id);
        public List<AgentProfile> Profiles() => inner.Profiles();
        public void SaveProfile(AgentProfile profile) => inner.SaveProfile(profile);
        public void RemoveProfile(Guid id, int version) => inner.RemoveProfile(id, version);
        public List<Entry> History() => inner.History();
        public bool FailReads { get; set; }
        public string? Result(Guid id) => FailReads ? throw new StorageException() : inner.Result(id);
        public void Delete(Guid id, bool history) => inner.Delete(id, history);
    }

    [Fact]
    public async Task FailedResultReadClearsPreviousTextAndSelection()
    {
        await Connect();
        var fault = new CommitBarrier(store, () => { });
        var vm = new WritingViewModel(new AgentEngine(fault, new WindowsCredentials(root), cloud));
        foreach (var input in new[] { "one", "two" })
        {
            var submission = Submit(input);
            (await cloud.Next()).Finish();
            Assert.Equal(Failure.None, (await submission).Failure);
        }
        await vm.Reload();
        await vm.OpenAsync(vm.Results.First());
        Assert.True(vm.ShowingResult);
        fault.FailReads = true;
        await vm.OpenAsync(vm.Results.Last());
        Assert.NotEmpty(vm.HistoryMessage);
        Assert.False(vm.ShowingResult);
        Assert.Empty(vm.SavedText);
        vm.Copy(nameof(vm.SavedText), _ => Assert.Fail("Stale copy"));
        Assert.True(vm.CanRetryRead);
        fault.FailReads = false;
        await vm.RetryReadAsync();
        Assert.False(vm.CanRetryRead);
        Assert.Equal(vm.Results.Last().Id, vm.Opened?.Id);
        await vm.OpenAsync(vm.Results.Last());
        Assert.Equal(vm.Results.Last().Id, vm.Opened?.Id);
    }

    [Fact]
    public async Task CommitBeforeCancelKeepsResultAndDispatchChecksStoredRevision()
    {
        await Connect();
        var first = Submit("one");
        var call = await cloud.Next();
        var waiting = Submit("two");
        store.SetConnection(null);
        call.Finish();
        var saved = await first;
        session.Tasks.Cancel(saved.TaskId);
        Assert.Equal("Synthetic result", store.Result(saved.TaskId!.Value));
        Assert.Equal(Failure.Stale, (await waiting).Failure);
        Assert.Equal(1, cloud.Submissions);
    }

    [Fact]
    public async Task SuspendAndTimeoutNeverReplay()
    {
        await Connect();
        var first = Submit("one");
        var call = await cloud.Next();
        var queued = Submit("two");
        session.Tasks.Suspend();
        Assert.True(call.Token.IsCancellationRequested);
        call.Finish();
        Assert.Equal(Failure.Uncertain, (await first).Failure);
        Assert.Equal(Failure.Cancelled, (await queued).Failure);
        var another = Submit("fresh");
        var fresh = await cloud.Next();
        fresh.Response.SetException(new OperationCanceledException());
        Assert.Equal(Failure.Timeout, (await another).Failure);
        Assert.Equal(2, cloud.Submissions);
        Assert.Equal(2, store.History().Count(e => e.Stage == Stage.Interrupted));
    }

    [Fact]
    public async Task CancelAllAndBoundedQuitPreservePreviousOutput()
    {
        await Connect();
        var prior = Submit("one");
        (await cloud.Next()).Finish();
        var saved = await prior;
        var active = Submit("two");
        var call = await cloud.Next();
        var waiting = Submit("three");
        session.Tasks.Cancel();
        Assert.Equal(Failure.Cancelled, (await waiting).Failure);
        Assert.True(call.Token.IsCancellationRequested);
        Assert.False(await session.Tasks.StopAsync(TimeSpan.FromMilliseconds(100)).WaitAsync(Wait));
        Assert.Null(session.Tasks.Prepare("late"));
        call.Finish();
        Assert.Equal(Failure.Cancelled, (await active).Failure);
        Assert.True(await session.Tasks.StopAsync(Wait));
        Assert.Equal(2, cloud.Submissions);
        Assert.Equal("Synthetic result", store.Result(saved.TaskId!.Value));
    }

    public void Dispose() => Directory.Delete(root, true);
}
