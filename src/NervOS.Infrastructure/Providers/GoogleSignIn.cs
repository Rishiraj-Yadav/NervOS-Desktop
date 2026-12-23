using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using NervOS.Application.Ports;

namespace NervOS.Infrastructure.Providers;

internal static class GoogleSignIn
{
    internal const string Scope = "https://www.googleapis.com/auth/gmail.readonly";
    private static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    internal static void Open(Uri address)
    {
        using var browser = Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true });
    }

    internal static async Task<(string Code, string Verifier, string Redirect)> AuthorizeAsync(
        string id, Action<Uri> open, CancellationToken token)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.ExclusiveAddressUse = true;
        listener.Start(2);
        var host = listener.LocalEndpoint.ToString()!;
        var redirect = $"http://{host}/";
        var state = Encode(RandomNumberGenerator.GetBytes(32));
        var verifier = Encode(RandomNumberGenerator.GetBytes(48));
        var challenge = Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var url = new Uri("https://accounts.google.com/o/oauth2/v2/auth?response_type=code&access_type=offline" +
            "&prompt=consent%20select_account&client_id=" + Uri.EscapeDataString(id) +
            "&scope=" + Uri.EscapeDataString(Scope) + "&redirect_uri=" + Uri.EscapeDataString(redirect) +
            $"&state={state}&code_challenge={challenge}&code_challenge_method=S256");
        token.ThrowIfCancellationRequested();
        open(url);

        using var remote = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
        using var stream = remote.GetStream();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var bytes = new byte[16384];
        int count = 0;
        while (count < bytes.Length)
        {
            var read = await stream.ReadAsync(bytes.AsMemory(count), timeout.Token).ConfigureAwait(false);
            if (read == 0) break;
            count += read;
            if (bytes.AsSpan(0, count).IndexOf("\r\n\r\n"u8) >= 0) break;
        }
        var lines = Encoding.ASCII.GetString(bytes, 0, count).Split("\r\n");
        if (count == bytes.Length || lines.Length < 4 || lines[^1] != "" || lines[^2] != "" ||
            lines[0].Split(' ') is not ["GET", var target, "HTTP/1.1"] || !target.StartsWith("/?", StringComparison.Ordinal) ||
            lines.Count(l => l.StartsWith("Host:", StringComparison.OrdinalIgnoreCase)) != 1 ||
            !lines.Contains("Host: " + host, StringComparer.OrdinalIgnoreCase))
            throw new GmailAuthorizationException();
        var query = System.Web.HttpUtility.ParseQueryString(target[1..]);
        var valid = query["state"] == state && query["error"] == null &&
            query.GetValues("code") is [{ Length: > 0 and <= 4096 }];
        var message = valid ? "Return to NervOS to check your Gmail connection. You can close this tab."
            : "Sign-in could not be confirmed. Return to NervOS and try again.";
        await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\n" +
            "Cache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'\r\n" +
            "Connection: close\r\n\r\n" + message), timeout.Token).ConfigureAwait(false);
        if (!valid) throw new GmailAuthorizationException();
        return (query["code"]!, verifier, redirect);
    }
}
