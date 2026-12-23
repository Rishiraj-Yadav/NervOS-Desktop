using NervOS.Core.Agents;

namespace NervOS.Application.Ports;

public interface IMcpClient
{
    Task<IMcpSession> ConnectAsync(Uri endpoint, bool modern, CancellationToken token);
}

public interface IMcpSession
{
    string Server { get; }
    string Version { get; }
    Task<McpCatalog> ListAsync(CancellationToken token);
    Task<McpResponse> CallAsync(string name, string arguments, CancellationToken token);
}

public sealed record McpCatalog(IReadOnlyList<McpTool> Tools, int Unsupported);
public sealed class McpResponse(string text, bool failed)
{
    public string Text => text;
    public bool Failed => failed;
}
