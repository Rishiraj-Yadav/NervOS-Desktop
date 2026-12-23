using System.Net;
using System.Text;
using System.Text.Json;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Providers;
using NervOS.Infrastructure.Security;
using Xunit;

namespace NervOS.IntegrationTests;

[Collection("Windows lifecycle")]
public sealed partial class McpTests : IDisposable
{
    private const string Address = "http://127.0.0.1:8000/mcp";
    private const string Modern = "2026-07-28";
    private readonly string root = Directory.CreateTempSubdirectory("NervOS-mcp-").FullName;
    private readonly ControlledCloud cloud = new();
    private readonly MockServer mock = new();
    private readonly McpClient client;
    private readonly AgentEngine engine;
    private static readonly ToolAgent Writer = new(Template.Writing);
    private IMcpGateway Gateway => engine.Mcp;
    private IToolManager Tools => engine.Tools;

    public McpTests()
    {
        new SqlitePreferences(root).Open();
        client = new(mock);
        engine = new(new WritingStore(root), new WindowsCredentials(root), cloud, mcp: client);
        engine.Restore();
    }

    public void Dispose()
    {
        client.Dispose();
        Directory.Delete(root, true);
        Assert.Equal(0, cloud.Checks + cloud.Submissions);
    }

    private sealed class MockServer : HttpMessageHandler
    {
        public int Requests, Calls, Lists;
        public bool ModernMode, Streamed, HoldCall, HoldList;
        public string Fault = "";
        public JsonElement Sent;
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests++;
            Assert.Equal(Address, request.RequestUri!.OriginalString);
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Null(request.Headers.Authorization);
            Assert.False(request.Headers.Contains("Cookie"));
            var body = JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(token));
            var method = body.GetProperty("method").GetString();
            var parameters = body.GetProperty("params");
            if (ModernMode)
            {
                Assert.Equal(Modern, parameters.GetProperty("_meta").GetProperty("io.modelcontextprotocol/protocolVersion").GetString());
                Assert.Equal(method, request.Headers.GetValues("Mcp-Method").Single());
                Assert.Equal(Modern, request.Headers.GetValues("MCP-Protocol-Version").Single());
            }
            else if (method != "initialize")
            {
                Assert.Equal("fixture", request.Headers.GetValues("Mcp-Session-Id").Single());
                Assert.Equal("2025-11-25", request.Headers.GetValues("MCP-Protocol-Version").Single());
            }
            if (method == "notifications/initialized")
            {
                Assert.False(body.TryGetProperty("id", out _));
                return new(HttpStatusCode.Accepted);
            }
            var id = body.GetProperty("id").GetInt32();
            var identity = new { name = "Workshop tools", version = "1.0" };
            var capabilities = new { tools = new { } };
            object result;
            switch (method)
            {
                case "server/discover":
                    Assert.True(ModernMode);
                    result = new
                    {
                        supportedVersions = new[] { Modern },
                        resultType = "complete",
                        capabilities,
                        _meta = new Dictionary<string, object> { ["io.modelcontextprotocol/serverInfo"] = identity }
                    };
                    break;
                case "initialize":
                    Assert.False(ModernMode);
                    result = new { protocolVersion = "2025-11-25", capabilities, serverInfo = identity };
                    break;
                case "tools/list":
                    if (parameters.TryGetProperty("cursor", out var cursor))
                    {
                        Assert.Equal("next", cursor.GetString());
                        result = new { tools = new[] { new { name = "nested", inputSchema = new { type = "object", properties = new { data = new { type = "array" } } } } } };
                        break;
                    }
                    Lists++;
                    if (HoldList && Lists > 1) { Started.SetResult(); await Release.Task.WaitAsync(TimeSpan.FromSeconds(8)); }
                    result = new
                    {
                        nextCursor = "next",
                        tools = new[] { new
                    {
                        name = "format_title",
                        description = Fault == "changed" ? "Changed" : "Format a workshop title using the selected style.",
                        inputSchema = new { type = "object", properties = new
                        {
                            title = new { type = "string", description = "The title to format" },
                            style = new { type = "string", @enum = new[] { "Sentence case", "Uppercase" } },
                            copies = new { type = "integer" },
                            numbered = new { type = "boolean" }
                        }, required = new[] { "title", "style" } }
                    } }
                    };
                    break;
                case "tools/call":
                    Calls++;
                    if (ModernMode) Assert.Equal("format_title", request.Headers.GetValues("Mcp-Name").Single());
                    Assert.Equal("format_title", parameters.GetProperty("name").GetString());
                    Sent = parameters.GetProperty("arguments");
                    if (HoldCall) { Started.SetResult(); await Release.Task.WaitAsync(TimeSpan.FromSeconds(8)); }
                    if (Fault == "lost") throw new HttpRequestException("synthetic private details");
                    result = new { content = new[] { new { type = "text", text = "WORKSHOP PLANNING" } }, isError = Fault == "tool" };
                    break;
                default: throw new InvalidOperationException();
            }
            var json = JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result });
            if (Fault == "wrong") json = json.Replace("\"id\":1", "\"id\":9");
            if (Fault == "duplicate") json = json.Replace("\"id\":1", "\"id\":1,\"id\":1");
            if (Fault == "large") json = new string('x', 530000);
            var response = new HttpResponseMessage(Fault == "redirect" ? HttpStatusCode.Redirect : HttpStatusCode.OK);
            if (method == "initialize") response.Headers.Add("Mcp-Session-Id", "fixture");
            response.Content = Streamed ? new StringContent($": keepalive\r\n\r\nevent: message\r\ndata: {json}\r\n\r\n", Encoding.UTF8, "text/event-stream") :
                new StringContent(json, Encoding.UTF8, "application/json");
            return response;
        }
    }

    private async Task<McpTool> Connect()
    {
        Assert.True(await Gateway.ConnectAsync(Address, mock.ModernMode));
        Assert.Equal(1, Gateway.ConnectedServer!.Catalog.Unsupported);
        return Assert.Single(Gateway.ConnectedServer.Catalog.Tools);
    }

    private static Dictionary<string, string> Values() => new() { ["title"] = "Workshop planning", ["style"] = "Uppercase", ["copies"] = "1", ["numbered"] = "false" };

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task DiscoveryReviewAndSingleDispatch(bool modern, bool stream)
    {
        mock.ModernMode = modern;
        mock.Streamed = stream;
        var tool = await Connect();
        var values = Values();
        Assert.Equal(ToolOutcome.Pending, Gateway.ReviewCall(Writer, tool, values));
        values["title"] = "replacement";
        var pending = Tools.Pending!;
        Assert.Contains(Address, pending.Scope);
        Assert.Contains("Workshop planning", pending.Preview);
        Assert.Equal(ToolOutcome.Blocked, Tools.Decide(pending.Id, true).Outcome);
        Assert.Equal(0, mock.Calls);
        var replies = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Gateway.ApproveCallAsync(pending.Id))));
        Assert.Equal("WORKSHOP PLANNING", Assert.Single(replies, r => r.Outcome == ToolOutcome.Completed).Output);
        Assert.Equal(1, mock.Calls);
        Assert.Equal(2, mock.Lists);
        Assert.Equal("Workshop planning", mock.Sent.GetProperty("title").GetString());
        Assert.Equal(1, mock.Sent.GetProperty("copies").GetInt32());
        Assert.False(mock.Sent.GetProperty("numbered").GetBoolean());
        Assert.Equal(4, mock.Sent.EnumerateObject().Count());
        Assert.DoesNotContain("Workshop", Assert.Single(Tools.Decisions).ToString());
        Assert.Empty(engine.History());
    }

    [Fact]
    public async Task UnsafeAddressesAndLocalOnlyNeverContactServer()
    {
        foreach (var address in new[] { "https://example.invalid/mcp", "http://localhost:8000/mcp", "http://127.0.0.1:8000/mcp?key=secret",
            "http://127.0.0.1:8000@other.invalid/mcp", "http://127.0.0.1:8000/../mcp", "http://127.0.0.1:8000/%2e", "http://127.0.0.1:22/" })
            Assert.False(await Gateway.ConnectAsync(address, false));
        engine.Models.SetLocalOnly(true);
        Assert.False(await Gateway.ConnectAsync(Address, false));
        Assert.Equal(0, mock.Requests);
    }

    [Theory]
    [InlineData("redirect")]
    [InlineData("wrong")]
    [InlineData("large")]
    [InlineData("duplicate")]
    public async Task BadDiscoveryFailsClosed(string fault)
    {
        mock.Fault = fault;
        Assert.False(await Gateway.ConnectAsync(Address, false));
        Assert.Null(Gateway.ConnectedServer);
        Assert.Equal(1, mock.Requests);
    }

    [Fact]
    public async Task PermissionsAndInputsAreValidated()
    {
        var tool = await Connect();
        Assert.False(Tools.SetPermission(Writer, ToolRegistry.External, ToolPermission.Allowed));
        Assert.Equal(ToolOutcome.Blocked, Tools.Request(Writer, ToolRegistry.External, "bypass").Outcome);
        Assert.Throws<ArgumentException>(() => Gateway.ReviewCall(Writer, tool, new Dictionary<string, string>()));
        foreach (var key in new[] { "copies", "style", "numbered", "unknown" })
        {
            var values = Values();
            values[key] = "bad";
            Assert.Throws<ArgumentException>(() => Gateway.ReviewCall(Writer, tool, values));
        }
        Assert.True(Tools.SetPermission(Writer, ToolRegistry.External, ToolPermission.Denied));
        Assert.Equal(ToolOutcome.Blocked, Gateway.ReviewCall(Writer, tool, Values()));
        Assert.Equal(ToolOutcome.Pending, Gateway.ReviewCall(new(Template.Study), tool, Values()));
        Assert.Equal(ToolOutcome.Denied, Tools.Decide(Tools.Pending!.Id, false).Outcome);
        Assert.Equal(0, mock.Calls);
    }

    [Theory]
    [InlineData("permission")]
    [InlineData("profile")]
    [InlineData("disconnect")]
    [InlineData("privacy")]
    [InlineData("sleep")]
    [InlineData("exit")]
    [InlineData("changed")]
    public async Task StaleApprovalCannotCallServer(string reason)
    {
        var profile = engine.Agents.SaveProfile(null, "Fixture", "", "Read", Destination.Supported[0]);
        var owner = new ToolAgent(Template.Writing, profile.Id, profile.Version);
        var tool = await Connect();
        Gateway.ReviewCall(owner, tool, Values());
        var id = Tools.Pending!.Id;
        switch (reason)
        {
            case "permission": Tools.SetPermission(owner, ToolRegistry.External, ToolPermission.Denied); break;
            case "profile": engine.Agents.SetEnabled(profile, false); break;
            case "disconnect": Gateway.Disconnect(); await Connect(); break;
            case "privacy": engine.Models.SetLocalOnly(true); break;
            case "sleep": engine.Tasks.Suspend(); break;
            case "exit": await engine.Tasks.StopAsync(TimeSpan.FromSeconds(5)); break;
            case "changed": mock.Fault = "changed"; break;
        }
        Assert.NotEqual(ToolOutcome.Completed, (await Gateway.ApproveCallAsync(id)).Outcome);
        Assert.Equal(0, mock.Calls);
        Assert.Null(Tools.Pending);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DisconnectRejectsLateResponses(bool beforeCall)
    {
        var tool = await Connect();
        mock.HoldList = beforeCall;
        mock.HoldCall = !beforeCall;
        Gateway.ReviewCall(Writer, tool, Values());
        var call = Gateway.ApproveCallAsync(Tools.Pending!.Id);
        await mock.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Gateway.Disconnect();
        mock.Release.SetResult();
        var result = await call;
        Assert.Equal(beforeCall ? ToolOutcome.Revoked : ToolOutcome.Uncertain, result.Outcome);
        Assert.Null(result.Output);
        Assert.Equal(beforeCall ? 0 : 1, mock.Calls);
    }

    [Theory]
    [InlineData("tool", ToolOutcome.Failed)]
    [InlineData("lost", ToolOutcome.Uncertain)]
    public async Task ErrorsNeverRetry(string fault, ToolOutcome expected)
    {
        var tool = await Connect();
        mock.Fault = fault;
        Gateway.ReviewCall(Writer, tool, Values());
        var reply = await Gateway.ApproveCallAsync(Tools.Pending!.Id);
        Assert.Equal(expected, reply.Outcome);
        Assert.Equal(1, mock.Calls);
        Assert.DoesNotContain("private", reply.Output ?? "");
    }
}
