using System.Buffers.Binary;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace CompanionFixture;

// Test companion only. One local session, no persistence or outbound connections.
internal sealed class WordCounter : IDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly X509Certificate2 certificate;
    private readonly CancellationTokenSource lifetime = new(TimeSpan.FromMinutes(10));
    public string Address { get; }
    public int Submissions { get; private set; }

    private readonly bool remote;

    public WordCounter(bool remote = false)
    {
        this.remote = remote;
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        using var issued = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
        // Windows TLS server credentials require a provider-backed private key.
        var pfx = issued.Export(X509ContentType.Pfx);
        try { certificate = X509CertificateLoader.LoadPkcs12(pfx, null); }
        finally { CryptographicOperations.ZeroMemory(pfx); }
        listener.Start(1);
        Address = $"nervos://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/{certificate.GetCertHashString(HashAlgorithmName.SHA256)}";
    }

    public async Task RunAsync(Action<string> showCode)
    {
        var token = lifetime.Token;
        using var peer = await listener.AcceptTcpClientAsync(token);
        listener.Stop();
        using var stream = new SslStream(peer.GetStream());
        await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, token);
        var session = Guid.Empty;
        async Task<JsonElement> Read(string action)
        {
            var size = new byte[4];
            await stream.ReadExactlyAsync(size, token);
            var count = BinaryPrimitives.ReadInt32BigEndian(size);
            if (count is < 2 or > 32768) throw new InvalidDataException();
            var bytes = new byte[count];
            await stream.ReadExactlyAsync(bytes, token);
            var json = JsonSerializer.Deserialize<JsonElement>(bytes, new JsonSerializerOptions { MaxDepth = 3, AllowDuplicateProperties = false });
            var id = json.GetProperty("session").GetGuid();
            if (id == Guid.Empty || (session != Guid.Empty && id != session) || json.GetProperty("version").GetInt32() != 1 ||
                json.GetProperty("action").GetString() != action) throw new InvalidDataException();
            session = id;
            return json;
        }
        async Task Write(string kind, Guid? taskId = null, int sequence = 0, int percent = 0, string? result = null)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new
            {
                version = 1,
                session,
                kind,
                name = remote ? "Workshop helper" : "Local word counter",
                scope = "text.progress.result",
                taskId,
                sequence,
                percent,
                result
            });
            var size = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(size, bytes.Length);
            await stream.WriteAsync(size, token);
            await stream.WriteAsync(bytes, token);
        }
        await Read("test");
        lifetime.CancelAfter(TimeSpan.FromMinutes(2));
        var code = remote ? Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) : RandomNumberGenerator.GetInt32(10000000, 100000000).ToString();
        showCode(code);
        await Write("challenge");
        if ((await Read("pair")).GetProperty("value").GetString() != code) return;
        lifetime.CancelAfter(TimeSpan.FromMinutes(10));
        await Write("paired");
        var seen = new HashSet<Guid>();
        while (true)
        {
            var id = (await Read("check")).GetProperty("taskId").GetGuid();
            if (id == Guid.Empty || !seen.Add(id)) return;
            await Write("ready", id);
            var submit = await Read("submit");
            if (submit.GetProperty("taskId").GetGuid() != id || submit.GetProperty("value").GetString() is not { Length: > 0 and <= 4000 } text) return;
            Submissions++;
            await Write("accepted", id, 1);
            await Write("progress", id, 2, 50);
            var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
            await Task.Delay(1200, token);
            await Write("completed", id, 3, 100, $"Words counted · {words}");
        }
    }

    public void Dispose()
    {
        lifetime.Cancel();
        listener.Stop();
        certificate.Dispose();
        lifetime.Dispose();
    }
}
