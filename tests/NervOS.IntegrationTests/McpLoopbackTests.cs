using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using NervOS.Application.Engine;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Providers;
using NervOS.Infrastructure.Security;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed partial class McpTests
{
    [Fact]
    public async Task StreamableHttpWorksAcrossRealLoopbackAndDoesNotFollowRedirects()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var token = timeout.Token;
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var address = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/mcp";
        using var transport = new McpClient();
        var desktop = new AgentEngine(new WritingStore(root), new WindowsCredentials(root), cloud, mcp: transport);
        desktop.Restore();

        async Task Respond(string method, object? result, bool redirect = false)
        {
            using var socket = await listener.AcceptTcpClientAsync(token);
            await using var stream = socket.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, false, 4096, true);
            Assert.Equal("POST /mcp HTTP/1.1", await reader.ReadLineAsync(token));
            int length = 0;
            while (await reader.ReadLineAsync(token) is { Length: > 0 } line)
            {
                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = int.Parse(line.Split(':')[1]);
                Assert.False(line.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase));
            }
            Assert.InRange(length, 1, 4096);
            var chars = new char[length];
            Assert.Equal(length, await reader.ReadBlockAsync(chars, token));
            var request = JsonSerializer.Deserialize<JsonElement>(new string(chars));
            Assert.Equal(method, request.GetProperty("method").GetString());
            if (method == "tools/call") Assert.Equal("echo", request.GetProperty("params").GetProperty("name").GetString());
            var body = result == null ? "" : JsonSerializer.Serialize(new { jsonrpc = "2.0", id = request.GetProperty("id").GetInt32(), result });
            var status = redirect ? $"307 Temporary Redirect\r\nLocation: {address}/other" : result == null ? "202 Accepted" : "200 OK";
            var response = $"HTTP/1.1 {status}\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: {body.Length}\r\n\r\n{body}";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response), token);
        }

        var connection = desktop.Mcp.ConnectAsync(address, false);
        await Respond("initialize", new { protocolVersion = "2025-11-25", serverInfo = new { name = "Fixture", version = "1" }, capabilities = new { tools = new { } } });
        await Respond("notifications/initialized", null);
        var catalog = new { tools = new[] { new { name = "echo", inputSchema = new { type = "object", properties = new { } } } } };
        await Respond("tools/list", catalog);
        Assert.True(await connection.WaitAsync(token));
        var tool = Assert.Single(desktop.Mcp.ConnectedServer!.Catalog.Tools);
        Assert.Equal(ToolOutcome.Pending, desktop.Mcp.ReviewCall(Writer, tool, new Dictionary<string, string>()));
        var call = desktop.Mcp.ApproveCallAsync(desktop.Tools.Pending!.Id);
        await Respond("tools/list", catalog);
        await Respond("tools/call", new { content = new[] { new { type = "text", text = "Fixture result" } } });
        Assert.Equal("Fixture result", (await call.WaitAsync(token)).Output);
        desktop.Mcp.Disconnect();
        var redirected = desktop.Mcp.ConnectAsync(address, false);
        await Respond("initialize", null, true);
        Assert.False(await redirected.WaitAsync(token));
        Assert.False(listener.Pending());
    }
}
