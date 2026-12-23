using System.Threading.Channels;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Security;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed class EngineTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("NervOS-engine-").FullName;
    private readonly ControlledCloud cloud = new();
    private readonly IAgentEngine engine;
    private static readonly Destination Model = Destination.Supported[0];
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(8);

    public EngineTests()
    {
        new SqlitePreferences(root).Open();
        engine = new AgentEngine(new WritingStore(root), new WindowsCredentials(root), cloud);
        Assert.Equal(Failure.None, engine.Restore());
    }

    private async Task Connect() =>
        Assert.Equal(Failure.None, await engine.Models.ConnectAsync(Model, "synthetic", false, default));

    private Task<Reply> Submit(string text, AgentProfile? profile = null, string? source = null)
    {
        var review = engine.Tasks.Prepare(text, profile, sourceName: source);
        Assert.NotNull(review);
        return engine.Tasks.SubmitAsync(review, text, true);
    }

    [Fact]
    public async Task ObserversCannotBlockOrFaultDispatchAndReceiveOnlyOrderedMetadata()
    {
        await Connect();
        var observed = Channel.CreateUnbounded<EngineEvent>();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        engine.Tasks.Changed += _ =>
        {
            entered.TrySetResult();
            release.Wait(Limit);
            throw new InvalidOperationException();
        };
        engine.Tasks.Changed += change => observed.Writer.TryWrite(change);
        var work = Submit("synthetic input");
        try
        {
            await entered.Task.WaitAsync(Limit);
            await cloud.Started.Task.WaitAsync(Limit);
            cloud.Response.SetResult(new(Failure.None, "synthetic output"));
            Assert.Equal(Failure.None, (await work.WaitAsync(Limit)).Failure);
        }
        finally { release.Set(); }

        var id = (await work).TaskId!.Value;
        foreach (var stage in new[] { Stage.Queued, Stage.Running, Stage.Completed })
        {
            var change = await observed.Reader.ReadAsync().AsTask().WaitAsync(Limit);
            Assert.Equal(new EngineEvent(id, stage, Failure.None, stage == Stage.Completed ? 0 : 1), change);
        }
        Assert.Equal([Stage.Queued, Stage.Running, Stage.Completed], engine.Events(id).Select(e => e.Stage));
        Assert.Equal(1, cloud.Submissions);
    }

    [Fact]
    public async Task QueuedDocumentLosesPermissionWhileOrdinaryEditsKeepTheReviewedPrompt()
    {
        await Connect();
        var agent = engine.Agents.SaveProfile(null, "Reviewer", "", "Original instructions", Model, true);
        var first = Submit("first");
        await cloud.Started.Task.WaitAsync(Limit);
        var document = Submit("synthetic document", agent, "example.txt");
        var text = Submit("synthetic text", agent);
        engine.Agents.SaveProfile(agent, agent.Name, "", "Changed instructions", Model, false);
        cloud.Response.SetResult(new(Failure.None, "synthetic result"));
        Assert.Equal(Failure.None, (await first.WaitAsync(Limit)).Failure);
        var denied = await document.WaitAsync(Limit);
        Assert.Equal(Failure.Stale, denied.Failure);
        Assert.Equal([Stage.Queued, Stage.Failed], engine.Events(denied.TaskId!.Value).Select(e => e.Stage));
        Assert.Equal(Failure.None, (await text.WaitAsync(Limit)).Failure);
        Assert.Equal(2, cloud.Submissions);
        Assert.Equal(agent.Instructions, cloud.Submitted!.Prompt);
        Assert.Equal(agent.Version, cloud.Submitted.Agent!.Version);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LateProbeCannotChangeAuthorityAfterSuspendOrStop(bool stop)
    {
        cloud.PendingCheck = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = engine.Models.ConnectAsync(Model, "synthetic", false, default);
        if (stop) Assert.True(await engine.Tasks.StopAsync(Limit));
        else engine.Tasks.Suspend();
        Assert.True(cloud.CheckToken.IsCancellationRequested);
        cloud.PendingCheck.SetResult(Failure.None);
        Assert.Equal(Failure.Cancelled, await pending.WaitAsync(Limit));
        Assert.Null(engine.Models.Connection);
        if (stop)
        {
            Assert.Equal(Failure.Cancelled, await engine.Models.ConnectAsync(Model, "synthetic", false, default));
            Assert.Equal(1, cloud.Checks);
        }
        else await Connect();
    }

    [Fact]
    public async Task ReviewCannotCrossEnginesEvenWithTheSameConnection()
    {
        Assert.Equal(Failure.None, await engine.Models.ConnectAsync(Model, "synthetic", true, default));
        var second = new AgentEngine(new WritingStore(root), new WindowsCredentials(root), cloud);
        Assert.Equal(Failure.None, second.Restore());
        Assert.Equal(engine.Models.Connection, second.Models.Connection);
        var review = engine.Tasks.Prepare("synthetic")!;
        Assert.Equal(Failure.Stale, (await second.Tasks.SubmitAsync(review, review.Text, true)).Failure);
        Assert.Empty(engine.History());
        Assert.Equal(0, cloud.Submissions);
    }

    private sealed class DelayedLocal : ILocalModels
    {
        public TaskCompletionSource<LocalCatalog> Catalog { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken Token { get; private set; }

        public Task<LocalCatalog> DiscoverAsync(CancellationToken token)
        {
            Token = token;
            return Catalog.Task;
        }

        public Task<Reply> GenerateAsync(Review review, CancellationToken token) =>
            throw new InvalidOperationException();
    }

    [Fact]
    public async Task SuspendRejectsLateLocalDiscoveryWithoutCloudAccess()
    {
        var local = new DelayedLocal();
        IAgentEngine isolated = new AgentEngine(new WritingStore(root), new WindowsCredentials(root), cloud, local);
        isolated.Restore();
        var pending = isolated.Models.DiscoverAsync(default);
        isolated.Tasks.Suspend();
        Assert.True(local.Token.IsCancellationRequested);
        var target = new Destination(Provider.Ollama, "test:1b", new string('a', 64));
        local.Catalog.SetResult(new(Failure.None, [target]));
        Assert.Equal(Failure.Cancelled, await pending.WaitAsync(Limit));
        Assert.Empty(isolated.Models.LocalModels);
        Assert.Null(isolated.Tasks.Prepare("synthetic", target: target));
        Assert.Equal(0, cloud.Checks + cloud.Submissions);
    }

    public void Dispose() => Directory.Delete(root, true);
}
