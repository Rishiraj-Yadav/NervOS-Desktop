using Microsoft.Data.Sqlite;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Security;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed class WritingTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("NervOS-writing-").FullName;
    private const string Key = "fake-key-NEVER-PERSIST-CLEAR";
    private const string Input = "Synthetic original 871019.";
    private const string Output = "A synthetic rewrite.";
    private static readonly Destination Model = Destination.Supported[2];
    private readonly ControlledCloud cloud = new();
    private readonly AgentEngine session;
    private readonly WritingStore store;
    private string Database => Path.Combine(root, "Data", "nervos.db");

    public WritingTests()
    {
        new SqlitePreferences(root).Open();
        store = new WritingStore(root);
        session = NewSession();
    }

    private AgentEngine NewSession() => new(store, new WindowsCredentials(root), cloud);
    private async Task Connect(bool remember = false) =>
        Assert.Equal(Failure.None, await session.Models.ConnectAsync(Model, Key, remember, default));

    private object? Query(string sql)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Database, Pooling = false }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar();
    }

    [Fact]
    public async Task MissingDeniedSessionAndRememberedKeysHaveDistinctLifetimes()
    {
        Assert.Equal(Failure.MissingKey, await session.Models.ConnectAsync(Model, "", false, default));
        Assert.Equal(0, cloud.Checks);
        cloud.CheckFailure = Failure.AccessDenied;
        Assert.Equal(Failure.AccessDenied, await session.Models.ConnectAsync(Model, Key, true, default));
        Assert.Null(store.Current());
        cloud.CheckFailure = Failure.None;
        await Connect();
        Assert.Equal(Failure.MissingKey, NewSession().Restore());
        Assert.False(Directory.Exists(Path.Combine(root, "Credentials")));
        await Connect(true);
        var restored = NewSession();
        Assert.Equal(Failure.None, restored.Restore());
        Assert.True(restored.Models.Connected);
        var file = Assert.Single(Directory.GetFiles(Path.Combine(root, "Credentials")));
        Assert.DoesNotContain(Key, System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(file)));
        Assert.Equal(Key, new WindowsCredentials(root).Read(session.Models.Connection!));
        var review = restored.Tasks.Prepare(Input)!;
        File.WriteAllBytes(file, [1, 2, 3]);
        Assert.Equal(Failure.Credentials, (await restored.Tasks.SubmitAsync(review, Input, true)).Failure);
        Assert.Equal(Failure.Credentials, NewSession().Restore());
        Assert.Equal(0, cloud.Submissions);
        restored.Models.Disconnect();
        Assert.False(File.Exists(file));
        Assert.Null(store.Current());
    }

    [Fact]
    public async Task ExistingKeyCannotCrossProvidersAndModelChangeRevokesApproval()
    {
        await Connect(true);
        var review = session.Tasks.Prepare(Input)!;
        Assert.Equal(Failure.Stale, await session.Models.TestExistingAsync(Destination.Supported[0], default));
        Assert.Equal(1, cloud.Checks);
        Assert.Equal(Failure.None, await session.Models.TestExistingAsync(Destination.Supported[3], default));
        Assert.Equal(2, cloud.Checks);
        Assert.Equal(Failure.Stale, (await session.Tasks.SubmitAsync(review, Input, true)).Failure);
        Assert.Equal(0, cloud.Submissions);
        Assert.True(session.Models.Connection!.Remember);
        Assert.Equal(Failure.None, NewSession().Restore());
    }

    [Fact]
    public async Task ReplacingRememberedKeyRetiresPreviousBlobAndReview()
    {
        await Connect(true);
        var previous = session.Tasks.Prepare(Input)!;
        var file = Assert.Single(Directory.GetFiles(Path.Combine(root, "Credentials")));
        await Connect();
        Assert.False(File.Exists(file));
        Assert.Equal(Failure.Stale, (await session.Tasks.SubmitAsync(previous, Input, true)).Failure);
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public async Task EditingCancellingOrChangingAuthorityPreventsDispatch()
    {
        await Connect();
        var first = session.Tasks.Prepare(Input)!;
        session.Tasks.Discard();
        Assert.Equal(Failure.Stale, (await session.Tasks.SubmitAsync(first, Input, true)).Failure);
        var second = session.Tasks.Prepare(Input)!;
        Assert.Equal(Failure.Stale, (await session.Tasks.SubmitAsync(second, Input + "!", true)).Failure);
        Assert.Equal(Failure.Stale, (await session.Tasks.SubmitAsync(second, Input, true)).Failure);
        Assert.Equal(Failure.Stale, (await session.Tasks.SubmitAsync(session.Tasks.Prepare(Input)!, Input, false)).Failure);
        Assert.Empty(store.History());
        var third = session.Tasks.Prepare(Input)!;
        store.SetConnection(null);
        Assert.Equal(Failure.Stale, (await session.Tasks.SubmitAsync(third, Input, true)).Failure);
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public async Task DuplicateRunClaimsExactlyOneTaskAndRejectsLateResponse()
    {
        await Connect();
        var review = session.Tasks.Prepare(Input)!;
        var first = session.Tasks.SubmitAsync(review, Input, true);
        await cloud.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Same(first, session.Tasks.SubmitAsync(review, Input, true));
        Assert.NotNull(session.Tasks.Prepare(Input));
        session.Tasks.Cancel();
        cloud.Response.SetResult(new(Failure.None, Output));
        Assert.Equal(Failure.Cancelled, (await first).Failure);
        Assert.Equal(Failure.Stale, (await session.Tasks.SubmitAsync(review, Input, true)).Failure);
        var entry = Assert.Single(store.History());
        Assert.Equal(Stage.Cancelled, entry.Stage);
        Assert.Null(store.Result(entry.Id));
        Assert.Equal(1, cloud.Submissions);
    }

    [Fact]
    public async Task ComparisonClearsAndOnlyRewriteReopensOfflineWithConfirmedDeletion()
    {
        await Connect();
        var vm = new WritingViewModel(session);
        await vm.InitializeAsync();
        vm.Navigate(true);
        vm.Draft = Input;
        vm.Prepare();
        vm.Consent = true;
        vm.Draft += "x";
        Assert.False(vm.CanSubmit);
        await vm.SubmitAsync();
        Assert.Equal(0, cloud.Submissions);
        vm.Draft = Input;
        vm.Prepare();
        vm.Consent = true;
        cloud.Response.SetResult(new(Failure.None, Output));
        await vm.SubmitAsync();
        Assert.Equal(Input, vm.Original);
        Assert.Equal(Output, vm.Output);
        var clipboard = new List<string>();
        vm.Copy(nameof(vm.Original), clipboard.Add);
        vm.Copy(nameof(vm.Output), clipboard.Add);
        Assert.Equal([Input, Output], clipboard);
        vm.Navigate(false);
        vm.Copy(nameof(vm.Original), clipboard.Add);
        Assert.Equal(2, clipboard.Count);
        Assert.Empty(vm.Original);
        Assert.Empty(vm.Draft);
        Assert.Empty(vm.Output);
        Assert.Equal(3L, Query("SELECT count(*) FROM TaskEvents"));
        var bytes = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Database));
        Assert.DoesNotContain(Input, bytes);
        Assert.DoesNotContain(Key, bytes);
        var offline = new WritingViewModel(NewSession());
        await offline.InitializeAsync();
        Assert.False(offline.Ready);
        var saved = Assert.Single(offline.Results);
        await offline.OpenAsync(saved);
        Assert.Equal(Output, offline.SavedText);
        offline.Copy(nameof(offline.SavedText), clipboard.Add);
        Assert.Equal([Input, Output, Output], clipboard);
        Assert.Equal(1, cloud.Submissions);
        Assert.Equal(1, cloud.Checks);
        await offline.DeleteAsync(saved, false, false);
        Assert.Equal(Output, store.Result(saved.Id));
        await offline.DeleteAsync(saved, false, true);
        Assert.Null(store.Result(saved.Id));
        Assert.Equal("Result deleted", Assert.Single(offline.History).Status);
        await offline.DeleteAsync(saved, true, false);
        Assert.Single(store.History());
        await offline.DeleteAsync(saved, true, true);
        Assert.Empty(store.History());
        Assert.Equal(0L, Query("SELECT count(*) FROM TaskEvents"));
    }

    [Theory]
    [InlineData(Failure.Refused, Stage.Failed)]
    [InlineData(Failure.Uncertain, Stage.Interrupted)]
    [InlineData(Failure.Timeout, Stage.Interrupted)]
    [InlineData(Failure.Empty, Stage.Failed)]
    [InlineData(Failure.RateLimited, Stage.Failed)]
    public async Task ProviderFailureNeverReplays(Failure failure, Stage expected)
    {
        await Connect();
        cloud.Response.SetResult(new(failure));
        var reply = await session.Tasks.SubmitAsync(session.Tasks.Prepare(Input)!, Input, true);
        Assert.Equal(failure, reply.Failure);
        Assert.Null(reply.Text);
        new SqlitePreferences(root).Open();
        var entry = Assert.Single(store.History());
        Assert.Equal(expected, entry.Stage);
        Assert.False(entry.HasResult);
        Assert.Equal(1, cloud.Submissions);
    }

    [Fact]
    public async Task RestartInterruptsUnfinishedWorkAndConfirmedHistoryRemovalCascades()
    {
        await Connect();
        var queued = Guid.NewGuid();
        var sent = Guid.NewGuid();
        IWritingStore records = store;
        records.Begin(queued, Guid.NewGuid(), session.Models.Connection!);
        records.Begin(sent, Guid.NewGuid(), session.Models.Connection!);
        records.Move(sent, Stage.Queued, Stage.Running);
        new SqlitePreferences(root).Open();
        Assert.All(records.History(), entry => Assert.Equal(Stage.Interrupted, entry.Stage));
        Assert.Equal(0, cloud.Submissions);
        cloud.Response.SetResult(new(Failure.None, Output));
        await session.Tasks.SubmitAsync(session.Tasks.Prepare(Input)!, Input, true);
        var saved = Assert.Single(records.History(), item => item.HasResult);
        session.Delete(saved.Id, true, true);
        Assert.Null(store.Result(saved.Id));
        Assert.Equal(2, store.History().Count);
        Assert.Equal(5L, Query("SELECT count(*) FROM TaskEvents"));
    }

    [Fact]
    public void EventSequenceIncludesPendingEventsAndIncrementsAfterPersistedEvents()
    {
        var id = Guid.NewGuid();
        store.BeginConnected(id, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Synthetic app", new string('A', 64));
        store.Move(id, Stage.Running, Stage.Cancelling, Failure.None, null, null, null);
        store.Move(id, Stage.Cancelling, Stage.Interrupted, Failure.Uncertain, null, null, null);

        Assert.Equal([Stage.Queued, Stage.Running, Stage.Cancelling, Stage.Interrupted], store.Events(id).Select(e => e.Stage));
        Assert.All(store.Events(id), e => Assert.Equal(1, e.Attempt));

        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWrite))
        using (var context = SqlitePreferences.Context(db))
        {
            var sequences = context.TaskEvents.Where(e => e.TaskId == id).OrderBy(e => e.Sequence).Select(e => e.Sequence).ToList();
            Assert.Equal([1, 2, 3, 4], sequences);
        }
    }

    [Fact]
    public async Task EventReaderAndActivityTimelineShowMoreThanFourSeededEvents()
    {
        await Connect();
        var id = Guid.NewGuid();
        store.Begin(id, Guid.NewGuid(), session.Models.Connection!);

        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWrite))
        using (var context = SqlitePreferences.Context(db))
        {
            context.TaskEvents.AddRange(
                new WritingEvent { TaskId = id, Sequence = 2, AtUtc = new DateTime(2026, 12, 24, 10, 0, 2, DateTimeKind.Utc), Stage = Stage.Running, Failure = Failure.None, Attempt = 1 },
                new WritingEvent { TaskId = id, Sequence = 3, AtUtc = new DateTime(2026, 12, 24, 10, 0, 3, DateTimeKind.Utc), Stage = Stage.Cancelling, Failure = Failure.None, Attempt = 1 },
                new WritingEvent { TaskId = id, Sequence = 4, AtUtc = new DateTime(2026, 12, 24, 10, 0, 4, DateTimeKind.Utc), Stage = Stage.Interrupted, Failure = Failure.None, Attempt = 1 },
                new WritingEvent { TaskId = id, Sequence = 5, AtUtc = new DateTime(2026, 12, 24, 10, 0, 5, DateTimeKind.Utc), Stage = Stage.Failed, Failure = Failure.None, Attempt = 1 },
                new WritingEvent { TaskId = id, Sequence = 6, AtUtc = new DateTime(2026, 12, 24, 10, 0, 6, DateTimeKind.Utc), Stage = Stage.Completed, Failure = Failure.None, Attempt = 1 });
            context.SaveChanges();
        }

        var events = store.Events(id);
        Assert.Equal(6, events.Count);
        Assert.Equal([Stage.Queued, Stage.Running, Stage.Cancelling, Stage.Interrupted, Stage.Failed, Stage.Completed], events.Select(e => e.Stage));
        Assert.All(events, e => Assert.Equal(1, e.Attempt));

        var view = new WritingViewModel(session);
        await view.InspectAsync(Assert.Single(store.History()));
        Assert.Equal(7, view.Timeline.Split('\n').Length);
        Assert.Contains("Queued", view.Timeline);
        Assert.Contains("Completed", view.Timeline);
    }

    [Fact]
    public async Task OversizedOrBlankInputNeverProducesReview()
    {
        await Connect();
        Assert.Null(session.Tasks.Prepare(" "));
        Assert.Null(session.Tasks.Prepare(new string('x', Review.MaxCharacters + 1)));
        Assert.NotNull(session.Tasks.Prepare(new string('x', Review.MaxCharacters)));
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public async Task SaveFailureRollsBackCompletionAndLeavesRescueText()
    {
        await Connect();
        Query("CREATE TRIGGER block BEFORE INSERT ON Results BEGIN SELECT RAISE(ABORT,'synthetic'); END");
        cloud.Response.SetResult(new(Failure.None, Output));
        var reply = await session.Tasks.SubmitAsync(session.Tasks.Prepare(Input)!, Input, true);
        Assert.Equal(Failure.Storage, reply.Failure);
        Assert.Equal(Output, reply.Text);
        var entry = Assert.Single(store.History());
        Assert.Equal(Stage.Failed, entry.Stage);
        Assert.False(entry.HasResult);
        Assert.Equal(0L, Query($"SELECT count(*) FROM TaskEvents WHERE Stage={(int)Stage.Completed}"));
        Assert.Equal(1, cloud.Submissions);
    }

    public void Dispose() => Directory.Delete(root, true);
}
