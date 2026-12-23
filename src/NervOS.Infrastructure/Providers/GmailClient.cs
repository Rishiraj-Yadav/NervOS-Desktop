using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Infrastructure.Providers;

public sealed class GmailClient : IGmail, IDisposable
{
    private const string Api = "https://gmail.googleapis.com/gmail/v1/users/me/";
    private readonly HttpClient http;
    private readonly Action<Uri> open;
    private readonly string file;
    private string id;
    private string secret;
    private byte[] Binding => Encoding.UTF8.GetBytes("NervOS/Gmail/v1/" + id);
    public bool Configured => id.Length > 0;
    public string? Account { get; private set; }

    private static readonly byte[] Registration = "NervOS/Gmail/Desktop/v1"u8.ToArray();

    private static (string Id, string Secret) ParseRegistration(byte[] data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            var config = doc.RootElement.GetProperty("installed");
            var client = config.GetProperty("client_id").GetString();
            if (client is not { Length: > 28 and <= 256 } || !char.IsAsciiDigit(client[0]) ||
                !client.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal) ||
                !client.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.')) throw new InvalidDataException();
            return (client, config.TryGetProperty("client_secret", out var s) ? s.GetString() ?? "" : "");
        }
        finally { CryptographicOperations.ZeroMemory(data); }
    }

    public void Configure(string path)
    {
        if (Configured || new Documents.LocalDocuments().ValidatePath(path) != ".json") throw new InvalidDataException();
        var (client, key) = ParseRegistration(ReadSmall(path));
        var data = JsonSerializer.SerializeToUtf8Bytes(new { installed = new { client_id = client, client_secret = key } });
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file + ".app", ProtectedData.Protect(data, Registration, DataProtectionScope.CurrentUser));
            id = client;
            secret = key;
        }
        finally { CryptographicOperations.ZeroMemory(data); }
    }

    public static GmailClient Create(string root)
    {
        string id = "", secret = "";
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "google-desktop.json");
            var saved = Path.Combine(root, "Credentials", "gmail.bin.app");
            if (File.Exists(saved)) (id, secret) = ParseRegistration(
                ProtectedData.Unprotect(ReadSmall(saved), Registration, DataProtectionScope.CurrentUser));
            else if (File.Exists(path)) (id, secret) = ParseRegistration(ReadSmall(path));
        }
        catch { /* No valid desktop registration. Leave the directory available offline. */ }
        return new(root, id, secret, GoogleSignIn.Open, new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(10)
        });
    }

    internal GmailClient(string root, string id, string secret, Action<Uri> open, HttpMessageHandler handler)
    {
        this.id = id;
        this.secret = secret;
        this.open = open;
        file = Path.Combine(root, "Credentials", "gmail.bin");
        http = new(handler) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 131072 };
        try { if (Configured && File.Exists(file)) Account = Read().Email; }
        catch { /* A new successful sign-in replaces unreadable credentials. */ }
    }

    private static byte[] ReadSmall(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length is <= 0 or > 32768) throw new InvalidDataException();
        var data = new byte[stream.Length];
        stream.ReadExactly(data);
        return data;
    }

    private sealed class Grant
    {
        public required string Email { get; init; }
        public required string Refresh { get; init; }
    }

    private Grant Read()
    {
        var data = ProtectedData.Unprotect(ReadSmall(file), Binding, DataProtectionScope.CurrentUser);
        try { return JsonSerializer.Deserialize<Grant>(data) ?? throw new InvalidDataException(); }
        finally { CryptographicOperations.ZeroMemory(data); }
    }

    private sealed class Login(GmailClient client, Grant grant) : IGmailLogin
    {
        public void Save() => client.Save(grant);
    }

    private void Save(Grant grant)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + "." + Guid.NewGuid().ToString("N");
        var data = JsonSerializer.SerializeToUtf8Bytes(grant);
        try
        {
            var encrypted = ProtectedData.Protect(data, Binding, DataProtectionScope.CurrentUser);
            using (var output = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(encrypted);
                output.Flush(true);
            }
            File.Move(temp, file, true);
            Account = grant.Email;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(data);
            File.Delete(temp);
        }
    }

    public void Forget()
    {
        try { File.Delete(file); }
        catch (DirectoryNotFoundException) { }
        Account = null;
    }

    public async Task<IGmailLogin> ConnectAsync(CancellationToken token)
    {
        if (!Configured) throw new GmailAuthorizationException();
        var auth = await GoogleSignIn.AuthorizeAsync(id, open, token).ConfigureAwait(false);
        var reply = await Exchange(new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = auth.Code,
            ["code_verifier"] = auth.Verifier,
            ["redirect_uri"] = auth.Redirect
        }, token).ConfigureAwait(false);
        var grant = new Grant
        {
            Refresh = Required(reply, "refresh_token"),
            Email = await Profile(Required(reply, "access_token"), token).ConfigureAwait(false)
        };
        return new Login(this, grant);
    }

    private async Task<JsonElement> Exchange(Dictionary<string, string> form, CancellationToken token)
    {
        form["client_id"] = id;
        if (secret.Length > 0) form["client_secret"] = secret;
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://oauth2.googleapis.com/token")
        {
            Content = new FormUrlEncodedContent(form)
        };
        var reply = await Send(request, token).ConfigureAwait(false);
        if ((reply.TryGetProperty("scope", out var scopes) ? scopes.GetString() != GoogleSignIn.Scope : form["grant_type"] != "refresh_token") ||
            !Required(reply, "token_type").Equals("Bearer", StringComparison.OrdinalIgnoreCase))
            throw new GmailAuthorizationException();
        return reply;
    }

    private static string Required(JsonElement response, string field) =>
        response.TryGetProperty(field, out var value) && value.GetString() is { Length: > 0 and <= 8192 } text
            ? text : throw new GmailAuthorizationException();

    private async Task<JsonElement> Send(HttpRequestMessage request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var response = await http.SendAsync(request, token).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.BadRequest && request.Method == HttpMethod.Get)
            throw new GmailQueryException();
        if (response.StatusCode == HttpStatusCode.Unauthorized ||
            request.Method == HttpMethod.Post && response.StatusCode == HttpStatusCode.BadRequest)
            throw new GmailAuthorizationException();
        if (response.StatusCode != HttpStatusCode.OK) throw new InvalidDataException();
        var data = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
        return JsonSerializer.Deserialize<JsonElement>(data, new JsonSerializerOptions { MaxDepth = 12 });
    }

    private async Task<JsonElement> Get(string path, string access, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Api + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        return await Send(request, token).ConfigureAwait(false);
    }

    private async Task<string> Profile(string access, CancellationToken token)
    {
        var email = Required(await Get("profile?fields=emailAddress", access, token).ConfigureAwait(false), "emailAddress");
        if (email.Length > 320 || !email.Contains('@') || email.Any(c => c is < '!' or > '~')) throw new GmailAuthorizationException();
        return email;
    }

    public async Task<string> SearchAsync(string query, CancellationToken token)
    {
        var grant = Read();
        if (Account != grant.Email || !GmailSearch.Valid(query)) throw new GmailAuthorizationException();
        var reply = await Exchange(new() { ["grant_type"] = "refresh_token", ["refresh_token"] = grant.Refresh }, token).ConfigureAwait(false);
        var access = Required(reply, "access_token");
        if (await Profile(access, token).ConfigureAwait(false) != grant.Email) throw new GmailAuthorizationException();
        var list = await Get($"messages?maxResults={GmailSearch.Limit}&fields=messages(id)&q=" +
            Uri.EscapeDataString(query), access, token).ConfigureAwait(false);
        if (!list.TryGetProperty("messages", out var items)) return "";
        var lines = new List<string>();
        foreach (var item in items.EnumerateArray().Take(GmailSearch.Limit))
        {
            var key = Required(item, "id");
            if (key.Length > 64 || !key.All(char.IsAsciiHexDigit)) throw new InvalidDataException();
            var message = await Get("messages/" + key +
                "?format=full&fields=snippet,payload(headers)&prettyPrint=false", access, token).ConfigureAwait(false);
            var headers = message.GetProperty("payload").GetProperty("headers");
            string Header(string name)
            {
                foreach (var h in headers.EnumerateArray())
                    if (name.Equals(h.GetProperty("name").GetString(), StringComparison.OrdinalIgnoreCase))
                        return Clean(h.GetProperty("value").GetString());
                return "—";
            }
            var snippet = message.TryGetProperty("snippet", out var value) ? Clean(WebUtility.HtmlDecode(value.GetString())) : "";
            lines.Add($"{lines.Count + 1}. {Header("Subject")}\nFrom: {Header("From")}  ·  {Header("Date")}\n{snippet}");
        }
        return string.Join("\n\n", lines);
    }

    private static string Clean(string? text) => new((text ?? "").Take(500).Select(c =>
        char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format ? ' ' : c).ToArray());

    public void Dispose() => http.Dispose();
}
