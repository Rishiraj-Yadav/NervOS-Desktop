using Microsoft.Data.Sqlite;
using NervOS.Application.Ports;
using NervOS.Application.Writing;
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
    private readonly WritingSession session;
    private readonly WritingStore store;
    private string Database => Path.Combine(root, "Data", "nervos.db");

    public WritingTests()
    {
        new SqlitePreferences(root).Open();
        store = new WritingStore(root);
        session = NewSession();
    }

    private WritingSession NewSession() => new(store, new WindowsCredentials(root), cloud);
    private async Task Connect(bool remember = false) =>
        Assert.Equal(Failure.None, await session.ConnectAsync(Model, Key, remember, default));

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
        Assert.Equal(Failure.MissingKey, await session.ConnectAsync(Model, "", false, default));
        Assert.Equal(0, cloud.Checks);
        cloud.CheckFailure = Failure.AccessDenied;
        Assert.Equal(Failure.AccessDenied, await session.ConnectAsync(Model, Key, true, default));
        Assert.Null(store.Current());
        cloud.CheckFailure = Failure.None;
        await Connect();
        Assert.Equal(Failure.MissingKey, NewSession().Restore());
        Assert.False(Directory.Exists(Path.Combine(root, "Credentials")));
        await Connect(true);
        var restored = NewSession();
        Assert.Equal(Failure.None, restored.Restore());
        Assert.True(restored.Connected);
        var file = Assert.Single(Directory.GetFiles(Path.Combine(root, "Credentials")));
        Assert.DoesNotContain(Key, System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(file)));
        Assert.Equal(Key, new WindowsCredentials(root).Read(session.Connection!));
        var review = restored.Prepare(Input)!;
        File.WriteAllBytes(file, [1, 2, 3]);
        Assert.Equal(Failure.Credentials, (await restored.SubmitAsync(review, Input, true)).Failure);
        Assert.Equal(Failure.Credentials, NewSession().Restore());
        Assert.Equal(0, cloud.Submissions);
        restored.Disconnect();
        Assert.False(File.Exists(file));
        Assert.Null(store.Current());
    }

    [Fact]
    public async Task ExistingKeyCannotCrossProvidersAndModelChangeRevokesApproval()
    {
        await Connect(true);
        var review = session.Prepare(Input)!;
        Assert.Equal(Failure.Stale, await session.TestExistingAsync(Destination.Supported[0], default));
        Assert.Equal(1, cloud.Checks);
        Assert.Equal(Failure.None, await session.TestExistingAsync(Destination.Supported[3], default));
        Assert.Equal(2, cloud.Checks);
        Assert.Equal(Failure.Stale, (await session.SubmitAsync(review, Input, true)).Failure);
        Assert.Equal(0, cloud.Submissions);
        Assert.True(session.Connection!.Remember);
        Assert.Equal(Failure.None, NewSession().Restore());
    }

    [Fact]
    public async Task ReplacingRememberedKeyRetiresPreviousBlobAndReview()
    {
        await Connect(true);
        var previous = session.Prepare(Input)!;
        var file = Assert.Single(Directory.GetFiles(Path.Combine(root, "Credentials")));
        await Connect();
        Assert.False(File.Exists(file));
        Assert.Equal(Failure.Stale, (await session.SubmitAsync(previous, Input, true)).Failure);
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public async Task EditingCancellingOrChangingAuthorityPreventsDispatch()
    {
        await Connect();
        var first = session.Prepare(Input)!;
        session.Discard();
        Assert.Equal(Failure.Stale, (await session.SubmitAsync(first, Input, true)).Failure);
        var second = session.Prepare(Input)!;
        Assert.Equal(Failure.Stale, (await session.SubmitAsync(second, Input + "!", true)).Failure);
        Assert.Equal(Failure.Stale, (await session.SubmitAsync(second, Input, true)).Failure);
        Assert.Equal(Failure.Stale, (await session.SubmitAsync(session.Prepare(Input)!, Input, false)).Failure);
        Assert.Empty(store.History());
        var third = session.Prepare(Input)!;
        store.SetConnection(null);
        Assert.Equal(Failure.Stale, (await session.SubmitAsync(third, Input, true)).Failure);
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public async Task DuplicateRunClaimsExactlyOneTaskAndRejectsLateResponse()
    {
        await Connect();
        var review = session.Prepare(Input)!;
        var first = session.SubmitAsync(review, Input, true);
        await cloud.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Same(first, session.SubmitAsync(review, Input, true));
        Assert.NotNull(session.Prepare(Input));
        session.Cancel();
        cloud.Response.SetResult(new(Failure.None, Output));
        Assert.Equal(Failure.Cancelled, (await first).Failure);
        Assert.Equal(Failure.Stale, (await session.SubmitAsync(review, Input, true)).Failure);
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
        var reply = await session.SubmitAsync(session.Prepare(Input)!, Input, true);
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
        records.Begin(queued, Guid.NewGuid(), session.Connection!);
        records.Begin(sent, Guid.NewGuid(), session.Connection!);
        records.Move(sent, Stage.Queued, Stage.Running);
        new SqlitePreferences(root).Open();
        Assert.All(records.History(), entry => Assert.Equal(Stage.Interrupted, entry.Stage));
        Assert.Equal(0, cloud.Submissions);
        cloud.Response.SetResult(new(Failure.None, Output));
        await session.SubmitAsync(session.Prepare(Input)!, Input, true);
        var saved = Assert.Single(records.History(), item => item.HasResult);
        session.Delete(saved.Id, true, true);
        Assert.Null(store.Result(saved.Id));
        Assert.Equal(2, store.History().Count);
        Assert.Equal(5L, Query("SELECT count(*) FROM TaskEvents"));
    }

    [Fact]
    public async Task OversizedOrBlankInputNeverProducesReview()
    {
        await Connect();
        Assert.Null(session.Prepare(" "));
        Assert.Null(session.Prepare(new string('x', Review.MaxCharacters + 1)));
        Assert.NotNull(session.Prepare(new string('x', Review.MaxCharacters)));
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public async Task SaveFailureRollsBackCompletionAndLeavesRescueText()
    {
        await Connect();
        Query("CREATE TRIGGER block BEFORE INSERT ON Results BEGIN SELECT RAISE(ABORT,'synthetic'); END");
        cloud.Response.SetResult(new(Failure.None, Output));
        var reply = await session.SubmitAsync(session.Prepare(Input)!, Input, true);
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
