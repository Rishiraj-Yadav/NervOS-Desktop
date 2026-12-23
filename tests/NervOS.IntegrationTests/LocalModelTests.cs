using System.Net;
using System.Text.Json;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Providers;
using NervOS.Infrastructure.Security;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed class LocalModelTests : IDisposable
{
    private static readonly Uri Endpoint = new("http://127.0.0.1:11434/");
    private readonly string root = Directory.CreateTempSubdirectory("NervOS-M3-").FullName;
    private readonly ControlledCloud cloud = new();
    private readonly FakeOllama transport = new();
    private readonly OllamaClient client;
    private readonly WritingStore store;

    public LocalModelTests()
    {
        new SqlitePreferences(root).Open();
        client = new OllamaClient(transport, Endpoint);
        store = new WritingStore(root);
    }

    private AgentEngine Open()
    {
        var session = new AgentEngine(store, new WindowsCredentials(root), cloud, client);
        session.Restore();
        return session;
    }

    [Fact]
    public async Task BatteryHoldKeepsLocalRequestQueuedUntilPluggedIn()
    {
        var battery = 1;
        var engine = new AgentEngine(store, new WindowsCredentials(root), cloud, client, onBattery: () => Volatile.Read(ref battery) == 1);
        engine.Restore();
        engine.SetLimits(new(PauseOnBattery: true));
        Assert.Equal(Failure.None, await engine.Models.DiscoverAsync(default));
        var review = engine.Tasks.Prepare("Synthetic", target: Assert.Single(engine.Models.LocalModels))!;
        var task = engine.Tasks.SubmitAsync(review, review.Text, true);
        await Task.Delay(200);
        Assert.Equal(Stage.Queued, Assert.Single(engine.History()).Stage);
        Assert.Equal(0, transport.ChatCalls);
        Volatile.Write(ref battery, 0);
        Assert.Equal(Failure.None, (await task.WaitAsync(TimeSpan.FromSeconds(8))).Failure);
        Assert.Equal(1, transport.ChatCalls);
        Assert.Equal(0, cloud.Submissions);
    }

    private sealed class FakeOllama : HttpMessageHandler
    {
        public string Digest = new('a', 64);
        public string Name = "test:1b";
        public bool Empty, Offline, Remote, Unknown, RemoteShow, CloudEnabled, Redirect;
        public int ChatCalls, Calls;
        public int Context = 8192;
        public string? Prompt;
        public string? Input;
        public TaskCompletionSource? Barrier;
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            Assert.Equal(Endpoint.GetLeftPart(UriPartial.Authority), request.RequestUri!.GetLeftPart(UriPartial.Authority));
            Assert.Null(request.Headers.Authorization);
            Assert.False(request.Headers.Contains("x-goog-api-key"));
            if (Offline) throw new HttpRequestException("Synthetic service offline");
            if (Redirect) return new HttpResponseMessage(HttpStatusCode.TemporaryRedirect)
            {
                Headers = { Location = new Uri("https://example.invalid/api/chat") }
            };

            var item = new Dictionary<string, object>
            {
                ["model"] = Name,
                ["name"] = Name,
                ["digest"] = Digest,
                ["size"] = 100000,
                ["details"] = new { format = "gguf" },
                ["capabilities"] = new[] { "completion" }
            };
            if (Remote) item["remote_host"] = "https://example.invalid";
            if (Unknown) item.Remove("capabilities");

            object response;
            switch (request.RequestUri.AbsolutePath)
            {
                case "/api/status":
                    response = new { cloud = new { disabled = !CloudEnabled } };
                    break;
                case "/api/tags":
                    response = new { models = Empty ? [] : new[] { item } };
                    break;
                case "/api/show":
                    var show = await request.Content!.ReadAsStringAsync(token);
                    Assert.DoesNotContain("Synthetic input", show);
                    Assert.Contains(Name + ":local", show);
                    if (RemoteShow) item["remote_model"] = "remote";
                    item["model_info"] = new Dictionary<string, object> { ["general.architecture"] = "test", ["test.context_length"] = Context };
                    response = item;
                    break;
                case "/api/chat":
                    ChatCalls++;
                    using (var doc = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token)))
                    {
                        var payload = doc.RootElement;
                        Assert.Equal(Name + ":local", payload.GetProperty("model").GetString());
                        Assert.False(payload.GetProperty("stream").GetBoolean());
                        Assert.False(payload.GetProperty("truncate").GetBoolean());
                        var messages = payload.GetProperty("messages");
                        Prompt = messages[0].GetProperty("content").GetString();
                        Input = messages[1].GetProperty("content").GetString();
                    }
                    Started.TrySetResult();
                    if (Barrier != null) await Barrier.Task;
                    response = new { done = true, done_reason = "stop", prompt_eval_count = 45, eval_count = 17, message = new { role = "assistant", content = "Synthetic result" } };
                    break;
                default:
                    throw new InvalidOperationException("Unexpected route");
            }
            return new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(response)) };
        }
    }

    [Fact]
    public async Task GuidedRunKeepsLocalStepsLocalAndRejectsChangedModel()
    {
        var engine = Open();
        Assert.Equal(Failure.None, engine.Models.SetLocalOnly(true));
        Assert.Equal(Failure.None, await engine.Models.DiscoverAsync(default));
        var model = Assert.Single(engine.Models.LocalModels);
        var steps = engine.Steps;
        Assert.True(steps.Start(Core.Agents.Template.Study, model, "Synthetic input"));
        var first = steps.Current!.Pending!;
        Assert.Equal(Failure.None, (await steps.ApproveAsync(first.Id, true)).Failure);
        var second = steps.Current!.Pending!;
        Assert.Equal("Synthetic result", second.Text);
        Assert.Equal(Failure.None, (await steps.ApproveAsync(second.Id, true)).Failure);
        Assert.Equal(second.Prompt, transport.Prompt);
        var final = steps.Current!.Pending!;
        transport.Digest = new string('b', 64);
        Assert.Equal(Failure.None, await engine.Models.DiscoverAsync(default));
        Assert.Equal(Failure.Stale, (await steps.ApproveAsync(final.Id, true)).Failure);
        Assert.Equal(2, transport.ChatCalls);
        Assert.Equal(0, cloud.Checks + cloud.Submissions);
    }

    [Fact]
    public async Task ProjectReviewerCanBeDuplicatedEditedDisabledAndRemovedWithoutChangingResults()
    {
        var vm = new WritingViewModel(Open());
        await vm.InitializeAsync();
        vm.Navigate(true);
        await vm.TogglePrivacyAsync();
        await vm.DiscoverAsync();
        Assert.Single(vm.Targets);
        vm.Edit(true, false);
        vm.Name = "Project Reviewer";
        vm.Purpose = "Identify risks";
        vm.Prompt = "List the risks.";
        vm.EditorTarget = vm.Targets[0];
        await vm.SaveAsync();
        var original = vm.Current.Agent!;
        Assert.True(vm.Ready);
        vm.Draft = "Synthetic input";
        vm.Prepare();
        Assert.True(vm.Reviewing);
        Assert.Equal(original.Instructions, vm.Instructions);
        vm.Consent = true;
        await vm.SubmitAsync();
        Assert.Equal(original.Instructions, transport.Prompt);
        Assert.Equal("Synthetic input", transport.Input);
        vm.ClearComparison();

        vm.Edit(false, true);
        vm.Name = "Second reviewer";
        vm.Prompt = "List next steps.";
        await vm.SaveAsync();
        var copy = vm.Current.Agent!;
        Assert.NotEqual(original.Id, copy.Id);
        var restarted = Open();
        Assert.True(restarted.Models.LocalOnly);
        Assert.Equal(2, restarted.Agents.Profiles.Count);
        Assert.Contains(original, restarted.Agents.Profiles);
        Assert.False(restarted.Models.Connected);

        vm.Current = vm.Choices.Single(c => c.Agent?.Id == original.Id);
        vm.Edit(false, false);
        vm.Name = "Updated reviewer";
        vm.Prompt = "Give one recommendation.";
        await vm.SaveAsync();
        Assert.Equal(2, vm.Current.Agent!.Version);
        Assert.Contains(copy, Open().Agents.Profiles);
        vm.Draft = "Synthetic input";
        vm.Prepare();
        vm.Consent = true;
        await vm.SubmitAsync();
        Assert.Equal("Give one recommendation.", transport.Prompt);
        Assert.Equal(2, transport.ChatCalls);
        vm.ClearComparison();
        await vm.UpdateProfileAsync(false);
        Assert.False(vm.Ready);
        vm.Draft = "Synthetic input";
        vm.Prepare();
        Assert.False(vm.Reviewing);
        await vm.UpdateProfileAsync(false);
        Assert.True(vm.Ready);
        await vm.UpdateProfileAsync(true);
        Assert.Equal(copy, Assert.Single(Open().Agents.Profiles));
        var history = store.History();
        Assert.Equal(2, history.Count);
        Assert.Contains(history, e => e.AgentName == "Updated reviewer" && e.AgentVersion == 2);
        Assert.Contains(history, e => e.AgentName == original.Name && e.AgentVersion == 1);
        Assert.All(history, e => Assert.Equal("Synthetic result", store.Result(e.Id)));
        var totals = Usage.Sum(store.Month(DateOnly.FromDateTime(DateTime.Now)));
        Assert.Equal(history.Count * 45L, totals.Input);
        Assert.Equal(history.Count * 17L, totals.Output);
        Assert.Equal(0, totals.UnknownCost);
        Assert.Equal(0, cloud.Checks + cloud.Submissions);
    }

    [Theory]
    [InlineData("empty", Failure.NoModels)]
    [InlineData("offline", Failure.LocalUnavailable)]
    [InlineData("metadata", Failure.LocalUnverified)]
    [InlineData("remote", Failure.LocalUnverified)]
    [InlineData("cloud", Failure.LocalUnverified)]
    [InlineData("cloud-tag", Failure.LocalUnverified)]
    [InlineData("redirect", Failure.LocalUnverified)]
    public async Task UnsafeOrUnavailableDiscoveryClearsStaleChoices(string condition, Failure expected)
    {
        var session = Open();
        session.Models.SetLocalOnly(true);
        Assert.Equal(Failure.None, await session.Models.DiscoverAsync(default));
        transport.Empty = condition == "empty";
        transport.Offline = condition == "offline";
        transport.Unknown = condition == "metadata";
        transport.Remote = condition == "remote";
        transport.CloudEnabled = condition == "cloud";
        transport.Redirect = condition == "redirect";
        if (condition == "cloud-tag") transport.Name = "hosted:cloud";
        Assert.Equal(expected, await session.Models.DiscoverAsync(default));
        Assert.Empty(session.Models.LocalModels);
        Assert.False(string.IsNullOrWhiteSpace(WritingViewModel.Explain(expected)));
        Assert.Equal(0, cloud.Checks + cloud.Submissions + transport.ChatCalls);
    }

    [Theory]
    [InlineData("stopped", Failure.LocalUnavailable)]
    [InlineData("digest", Failure.LocalUnverified)]
    [InlineData("remote", Failure.LocalUnverified)]
    [InlineData("context", Failure.Limit)]
    [InlineData("redirect", Failure.LocalUnverified)]
    public async Task DispatchRechecksIdentityAndNeverFallsBack(string condition, Failure expected)
    {
        var session = Open();
        session.Models.SetLocalOnly(true);
        await session.Models.DiscoverAsync(default);
        var review = session.Tasks.Prepare("Synthetic input", target: Assert.Single(session.Models.LocalModels))!;
        transport.Offline = condition == "stopped";
        transport.RemoteShow = condition == "remote";
        transport.Redirect = condition == "redirect";
        if (condition == "digest") transport.Digest = new string('b', 64);
        if (condition == "context") transport.Context = 512;
        var reply = await session.Tasks.SubmitAsync(review, review.Text, true);
        Assert.Equal(expected, reply.Failure);
        Assert.False(Assert.Single(store.History()).HasResult);
        Assert.Equal(0, cloud.Checks + cloud.Submissions + transport.ChatCalls);
    }

    [Theory]
    [InlineData("http://192.0.2.1:11434/")]
    [InlineData("http://localhost:11434/")]
    [InlineData("http://127.0.0.1:11434@example.invalid/")]
    [InlineData("https://127.0.0.1:11434/")]
    [InlineData("http://127.0.0.1:11435/")]
    public void OnlyFixedLoopbackIsAccepted(string uri)
    {
        Assert.Throws<ArgumentException>(() => new OllamaClient(transport, new Uri(uri)));
        Assert.Equal(0, transport.Calls);
    }

    [Fact]
    public async Task LocalOnlyBlocksExistingCloudConnectionEvenAfterRestart()
    {
        var session = Open();
        var target = Destination.Supported[0];
        Assert.Equal(Failure.None, await session.Models.ConnectAsync(target, "synthetic", true, default));
        var reviewed = session.Tasks.Prepare("Synthetic input")!;
        cloud.Checks = 0;
        session.Models.SetLocalOnly(true);
        Assert.Equal(Failure.Stale, (await session.Tasks.SubmitAsync(reviewed, reviewed.Text, true)).Failure);
        session = Open();
        Assert.True(session.Models.LocalOnly);
        foreach (var model in Destination.Supported)
        {
            Assert.Equal(Failure.LocalOnly, await session.Models.ConnectAsync(model, "synthetic", false, default));
            Assert.Equal(Failure.LocalOnly, await session.Models.TestExistingAsync(model, default));
            Assert.Null(session.Tasks.Prepare("Synthetic input", target: model));
        }
        Assert.Equal(Failure.None, await session.Models.DiscoverAsync(default));
        Assert.Equal(0, cloud.Checks + cloud.Submissions);
    }

    [Fact]
    public async Task LocalBudgetIncludesInstructionsUtf8TemplateAndOutputReserve()
    {
        var session = Open();
        await session.Models.DiscoverAsync(default);
        const string text = "Synthetic π";
        var target = Assert.Single(session.Models.LocalModels);
        var profile = session.Agents.SaveProfile(null, "Reviewer", "", "Summarize.", target);
        int required = System.Text.Encoding.UTF8.GetByteCount(profile.Instructions + text) + 512 + 1024;
        foreach (int offset in new[] { -1, 0, 1 })
        {
            transport.Context = required + offset;
            var review = session.Tasks.Prepare(text, profile)!;
            var result = await session.Tasks.SubmitAsync(review, text, true);
            Assert.Equal(offset < 0 ? Failure.Limit : Failure.None, result.Failure);
            if (offset < 0) Assert.Equal(0, transport.ChatCalls);
        }
        Assert.Equal(2, transport.ChatCalls);
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public async Task PrivacyChangeRejectsLateCloudProbe()
    {
        var session = Open();
        cloud.PendingCheck = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var probe = session.Models.ConnectAsync(Destination.Supported[0], "synthetic", true, default);
        session.Models.SetLocalOnly(true);
        Assert.True(cloud.CheckToken.IsCancellationRequested);
        cloud.PendingCheck.SetResult(Failure.None);
        Assert.Equal(Failure.Cancelled, await probe);
        Assert.Null(Open().Models.Connection);
    }

    [Fact]
    public async Task OfflineLocalTaskCannotUseAnAvailableCloudConnection()
    {
        var session = Open();
        Assert.Equal(Failure.None, await session.Models.ConnectAsync(Destination.Supported[0], "synthetic", false, default));
        await session.Models.DiscoverAsync(default);
        var review = session.Tasks.Prepare("Synthetic input", target: Assert.Single(session.Models.LocalModels))!;
        transport.Offline = true;
        cloud.Response.SetResult(new(Failure.None, "Unexpected fallback"));
        Assert.Equal(Failure.LocalUnavailable, (await session.Tasks.SubmitAsync(review, review.Text, true)).Failure);
        Assert.True(session.Models.Connected);
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public void InvalidOrConflictingProfilesDoNotReplaceSavedSettings()
    {
        var session = Open();
        var target = Destination.Supported[0];
        var saved = session.Agents.SaveProfile(null, "Reviewer", "", "Check.", target);
        foreach (var invalid in new[] { " ", " reviewer ", "Writing Assistant", new string('a', 81) })
            Assert.Throws<ArgumentException>(() => session.Agents.SaveProfile(null, invalid, "", "Check.", target));
        Assert.Throws<ArgumentException>(() => session.Agents.SaveProfile(saved, saved.Name, "", " ", target));
        Assert.Throws<ArgumentException>(() => session.Agents.SaveProfile(saved, saved.Name, "", "Check.", new(Provider.Ollama, "unknown")));
        Assert.Equal(saved, Assert.Single(Open().Agents.Profiles));
    }

    [Fact]
    public async Task PrivacyChangeRevokesRunningCloudWork()
    {
        var session = Open();
        await session.Models.ConnectAsync(Destination.Supported[2], "synthetic", false, default);
        var review = session.Tasks.Prepare("Synthetic input")!;
        var work = session.Tasks.SubmitAsync(review, review.Text, true);
        await cloud.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        session.Models.SetLocalOnly(true);
        cloud.Response.SetResult(new(Failure.None, "Synthetic late output"));
        Assert.Equal(Failure.Cancelled, (await work).Failure);
        Assert.False(Assert.Single(store.History()).HasResult);
        Assert.Equal(1, cloud.Submissions);
    }

    [Fact]
    public async Task DisableCancelsLocalWorkAndDiscardsLateOutput()
    {
        var session = Open();
        await session.Models.DiscoverAsync(default);
        var target = Assert.Single(session.Models.LocalModels);
        var agent = session.Agents.SaveProfile(null, "Tester", "", "Read this.", target);
        transport.Barrier = new();
        var work = session.Tasks.SubmitAsync(session.Tasks.Prepare("Synthetic input", agent)!, "Synthetic input", true);
        await transport.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        session.Agents.SetEnabled(agent, false);
        transport.Barrier.SetResult();
        Assert.Equal(Failure.Cancelled, (await work).Failure);
        Assert.False(Assert.Single(store.History()).HasResult);
    }

    public void Dispose()
    {
        client.Dispose();
        Directory.Delete(root, true);
    }
}
