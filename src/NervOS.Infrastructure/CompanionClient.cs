using System.Buffers.Binary;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;
using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Infrastructure;

public sealed class CompanionClient : ICompanionClient
{
    private readonly Func<IPEndPoint, IPEndPoint> destination;

    public CompanionClient() : this(endpoint => endpoint) { }
    internal CompanionClient(Func<IPEndPoint, IPEndPoint> destination) => this.destination = destination;

    public async Task<ICompanionChannel> OpenAsync(CompanionAddress address, CancellationToken token)
    {
        var client = new TcpClient(AddressFamily.InterNetwork);
        try
        {
            if (address.Remote && address.Port != 443) throw new InvalidDataException();
            var host = address.RemoteHost ?? "127.0.0.1";
            var endpoint = new IPEndPoint(IPAddress.Parse(host), address.Port);
            await client.ConnectAsync(destination(endpoint), token).ConfigureAwait(false);
            var tls = new SslStream(client.GetStream());
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = host,
                EnabledSslProtocols = address.Remote ? SslProtocols.Tls12 | SslProtocols.Tls13 : SslProtocols.None,
                AllowRenegotiation = false,
                AllowTlsResume = false,
                CertificateChainPolicy = new() { DisableCertificateDownloads = true, RevocationMode = X509RevocationMode.NoCheck },
                RemoteCertificateValidationCallback = (_, cert, _, _) => cert is X509Certificate2 leaf &&
                    leaf.NotBefore.ToUniversalTime() <= DateTime.UtcNow && leaf.NotAfter.ToUniversalTime() > DateTime.UtcNow +
                    (address.Remote ? CompanionInfo.RemoteLifetime + TimeSpan.FromMinutes(3) : TimeSpan.Zero) &&
                    leaf.GetCertHashString(HashAlgorithmName.SHA256) == address.Fingerprint
            }, token).ConfigureAwait(false);
            return new Channel(client, tls);
        }
        catch { client.Dispose(); throw; }
    }

    private sealed class Channel(TcpClient client, SslStream tls) : ICompanionChannel
    {
        private static readonly JsonSerializerOptions Json = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            MaxDepth = 3,
            AllowDuplicateProperties = false,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public async Task SendAsync(Guid session, string action, Guid? task, string? value, CancellationToken token)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new { version = 1, session, action, taskId = task, value }, Json);
            var size = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(size, bytes.Length);
            try
            {
                await tls.WriteAsync(size, token).ConfigureAwait(false);
                await tls.WriteAsync(bytes, token).ConfigureAwait(false);
            }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }

        // One pending read detects EOF without probes or a second concurrent reader.
        private Task<AppFrame>? idle;
        public bool IdleEnded => idle?.IsCompleted == true;

        public async Task<AppFrame> ReceiveAsync(CancellationToken token)
        {
            var pending = idle;
            idle = null;
            var frame = pending == null ? await ReadFrameAsync(token).ConfigureAwait(false)
                : await pending.WaitAsync(token).ConfigureAwait(false);
            if (frame.Kind is "paired" or "completed" or "failed" or "cancelled")
            {
                idle = ReadFrameAsync(CancellationToken.None);
                _ = idle.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            }
            return frame;
        }

        private async Task<AppFrame> ReadFrameAsync(CancellationToken token)
        {
            var size = new byte[4];
            await tls.ReadExactlyAsync(size, token).ConfigureAwait(false);
            var count = BinaryPrimitives.ReadInt32BigEndian(size);
            if (count is < 2 or > 262144) throw new InvalidDataException();
            var buffer = new byte[count];
            await tls.ReadExactlyAsync(buffer, token).ConfigureAwait(false);
            return JsonSerializer.Deserialize<AppFrame>(buffer, Json) ?? throw new InvalidDataException();
        }

        public void Dispose()
        {
            client.Dispose();
            tls.Dispose();
        }
    }
}
