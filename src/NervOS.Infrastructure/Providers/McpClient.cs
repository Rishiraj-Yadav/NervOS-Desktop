using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Infrastructure.Providers;

public sealed class McpClient : IMcpClient, IDisposable
{
    private readonly HttpClient client;
    public McpClient() : this(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        ActivityHeadersPropagator = null,
        PooledConnectionLifetime = TimeSpan.Zero,
        ConnectTimeout = TimeSpan.FromSeconds(4),
        MaxResponseHeadersLength = 16
    })
    { }

    internal McpClient(HttpMessageHandler handler) => client = new HttpClient(handler);
    public void Dispose() => client.Dispose();

    public async Task<IMcpSession> ConnectAsync(Uri endpoint, bool modern, CancellationToken token)
    {
        if (McpPolicy.Endpoint(endpoint.OriginalString) == null) throw new InvalidDataException();
        var session = new Session(client, endpoint, modern);
        await session.Initialize(token).ConfigureAwait(false);
        return session;
    }

    private sealed class Session(HttpClient http, Uri endpoint, bool modern) : IMcpSession
    {
        private const int MaxBytes = 512 * 1024;
        private static readonly object ClientInfo = new { name = "NervOS", version = "0.1.0" };
        private string? sessionId;
        private int sequence;
        private bool listed;
        public string Server { get; private set; } = "";
        public string Version { get; private set; } = modern ? "2026-07-28" : "2025-11-25";

        public async Task Initialize(CancellationToken token)
        {
            var result = modern
                ? await Send("server/discover", [], token).ConfigureAwait(false)
                : await Send("initialize", new() { ["protocolVersion"] = Version, ["clientInfo"] = ClientInfo, ["capabilities"] = new { } }, token).ConfigureAwait(false);
            if (modern && !result.GetProperty("supportedVersions").EnumerateArray().Any(v => v.GetString() == Version))
                throw new InvalidDataException();
            Server = modern ? result.TryGetProperty("_meta", out var meta) &&
                meta.TryGetProperty("io.modelcontextprotocol/serverInfo", out var info)
                ? info.GetProperty("name").GetString() ?? "" : "Local MCP server"
                : result.GetProperty("serverInfo").GetProperty("name").GetString() ?? "";
            if (Server.Length is 0 or > 100 || Server.Any(char.IsControl) || !McpPolicy.Plain(Server) ||
                result.GetProperty("capabilities").GetProperty("tools").ValueKind != JsonValueKind.Object)
                throw new InvalidDataException();
            if (!modern)
            {
                Version = result.GetProperty("protocolVersion").GetString() switch
                {
                    "2025-11-25" or "2025-06-18" or "2025-03-26" => result.GetProperty("protocolVersion").GetString()!,
                    _ => throw new InvalidDataException()
                };
                await Send("notifications/initialized", [], token).ConfigureAwait(false);
            }
        }

        private async Task<JsonElement> Send(string method, Dictionary<string, object> parameters, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var notification = method == "notifications/initialized";
            var id = Interlocked.Increment(ref sequence);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            request.Headers.Accept.ParseAdd("application/json, text/event-stream");
            if (sessionId != null) request.Headers.Add("Mcp-Session-Id", sessionId);
            if (method != "initialize") request.Headers.Add("MCP-Protocol-Version", Version);
            if (modern)
            {
                request.Headers.Add("Mcp-Method", method);
                if (method == "tools/call") request.Headers.Add("Mcp-Name", (string)parameters["name"]);
                parameters["_meta"] = new Dictionary<string, object>
                {
                    ["io.modelcontextprotocol/protocolVersion"] = Version,
                    ["io.modelcontextprotocol/clientInfo"] = ClientInfo,
                    ["io.modelcontextprotocol/clientCapabilities"] = new { }
                };
            }
            var body = new Dictionary<string, object> { ["jsonrpc"] = "2.0", ["method"] = method, ["params"] = parameters };
            if (!notification) body["id"] = id;
            request.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(body));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (response.Headers.TryGetValues("Mcp-Session-Id", out var values))
            {
                var value = values.Single();
                if (modern || value.Length is < 1 or > 256 || value.Any(c => c is < '!' or > '~') ||
                    method != "initialize" && value != sessionId) throw new InvalidDataException();
                sessionId = value;
            }
            if (notification && response.StatusCode == HttpStatusCode.Accepted) return default;
            if (notification || response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaxBytes)
                throw new InvalidDataException();
            var media = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
            if (media is not ("application/json" or "text/event-stream")) throw new InvalidDataException();
            await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            var buffer = new byte[8192];
            using var payload = new MemoryStream();
            int total = 0;
            var line = new StringBuilder();
            var utf8 = new UTF8Encoding(false, true);
            int count;
            while ((count = await stream.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
            {
                total += count;
                if (total > MaxBytes) throw new InvalidDataException();
                if (media == "application/json") { payload.Write(buffer, 0, count); continue; }
                for (int i = 0; i < count; i++)
                {
                    if (buffer[i] != '\n') { payload.WriteByte(buffer[i]); continue; }
                    var part = utf8.GetString(payload.GetBuffer(), 0, (int)payload.Length).TrimEnd('\r');
                    payload.SetLength(0);
                    if (part.StartsWith("data:", StringComparison.Ordinal)) line.AppendLine(part[5..]);
                    if (part.Length != 0 || line.Length == 0) continue;
                    var data = line.ToString();
                    line.Clear();
                    if (string.IsNullOrWhiteSpace(data)) continue;
                    var message = Parse(Encoding.UTF8.GetBytes(data));
                    if (message.TryGetProperty("method", out var notice) && !message.TryGetProperty("id", out _) &&
                        notice.GetString() is "notifications/progress" or "notifications/message") continue;
                    return Result(message, id);
                }
            }
            if (media != "application/json") throw new InvalidDataException();
            return Result(Parse(payload.ToArray()), id);
        }

        private static JsonElement Parse(byte[] bytes) => JsonSerializer.Deserialize<JsonElement>(bytes,
            new JsonSerializerOptions { MaxDepth = 24, AllowDuplicateProperties = false });

        private static JsonElement Result(JsonElement envelope, int id)
        {
            if (envelope.GetProperty("jsonrpc").GetString() != "2.0" || envelope.GetProperty("id").GetInt32() != id ||
                envelope.TryGetProperty("error", out _) || envelope.TryGetProperty("method", out _)) throw new InvalidDataException();
            var result = envelope.GetProperty("result");
            if (result.TryGetProperty("resultType", out var kind) && kind.GetString() != "complete")
                throw new InvalidDataException();
            return result;
        }

        public async Task<McpCatalog> ListAsync(CancellationToken token)
        {
            if (modern && listed)
            {
                var expected = Server;
                await Initialize(token).ConfigureAwait(false);
                if (Server != expected) throw new InvalidDataException();
            }
            listed = true;
            var tools = new List<McpTool>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var arguments = new Dictionary<string, object>();
            for (var page = 0; page < 5; page++)
            {
                var result = await Send("tools/list", arguments, token).ConfigureAwait(false);
                foreach (var item in result.GetProperty("tools").EnumerateArray())
                {
                    var name = item.GetProperty("name").GetString() ?? "";
                    if (!seen.Add(name) || seen.Count > 100) throw new InvalidDataException();
                    if (McpSchema.Read(item, name) is { } tool) tools.Add(tool);
                }
                if (!result.TryGetProperty("nextCursor", out var cursor) || cursor.ValueKind == JsonValueKind.Null)
                    return new(tools.AsReadOnly(), seen.Count - tools.Count);
                if (cursor.GetString() is not { Length: > 0 and <= 2048 } next) throw new InvalidDataException();
                arguments["cursor"] = next;
            }
            throw new InvalidDataException();
        }

        public async Task<McpResponse> CallAsync(string name, string arguments, CancellationToken token)
        {
            var result = await Send("tools/call", new() { ["name"] = name, ["arguments"] = Parse(Encoding.UTF8.GetBytes(arguments)) }, token).ConfigureAwait(false);
            var text = new StringBuilder();
            foreach (var part in result.GetProperty("content").EnumerateArray())
            {
                if (part.GetProperty("type").GetString() == "text") text.AppendLine(part.GetProperty("text").GetString());
                else text.AppendLine("[Non-text content omitted]");
            }
            if (text.Length == 0 && result.TryGetProperty("structuredContent", out var structured)) text.Append(structured.GetRawText());
            var output = text.ToString().Trim();
            if (output.Length > 32000 || !McpPolicy.Plain(output)) throw new InvalidDataException();
            return new(output.Length == 0 ? "The server returned no text." : output,
                result.TryGetProperty("isError", out var error) && error.GetBoolean());
        }
    }
}
