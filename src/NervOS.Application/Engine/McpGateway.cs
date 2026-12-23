using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Application.Engine;

public sealed record McpConnection(string Address, string Server, string Version, McpCatalog Catalog)
{
    public override string ToString() => "External tool connection";
}

public interface IMcpGateway
{
    McpConnection? ConnectedServer { get; }
    Task<bool> ConnectAsync(string address, bool modern);
    void Disconnect();
    ToolOutcome ReviewCall(ToolAgent owner, McpTool tool, IReadOnlyDictionary<string, string> values);
    Task<ToolResult> ApproveCallAsync(Guid id);
}

internal sealed partial class ToolManager : IMcpGateway
{
    private IMcpSession? server;
    private McpConnection? connected;
    private CancellationTokenSource? operation;
    private ToolApproval? calling;
    private bool Occupied => moving || calling != null;
    public McpConnection? ConnectedServer { get { lock (state.Gate) return connected; } }

    public void Disconnect()
    {
        lock (state.Gate)
        {
            connected = null;
            server = null;
            if (operation != null) _ = operation.CancelAsync();
            if (pending?.External != null) Finish(pending, ToolOutcome.Revoked);
        }
    }

    public async Task<bool> ConnectAsync(string address, bool modern)
    {
        if (McpPolicy.Endpoint(address) is not { } endpoint || client == null) return false;
        using var check = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        Task<IMcpSession> opening;
        try
        {
            lock (state.Gate)
            {
                if (state.Stopping || models.LocalOnly || operation != null || connected != null) return false;
                operation = check;
                opening = client.ConnectAsync(endpoint, modern, check.Token);
            }
            var session = await opening.ConfigureAwait(false);
            check.Token.ThrowIfCancellationRequested();
            var catalog = await session.ListAsync(check.Token).ConfigureAwait(false);
            lock (state.Gate)
            {
                if (check.IsCancellationRequested || state.Stopping || models.LocalOnly) return false;
                server = session;
                connected = new(address, session.Server, session.Version, catalog);
                return true;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { return false; }
        finally { lock (state.Gate) if (operation == check) operation = null; }
    }

    public ToolOutcome ReviewCall(ToolAgent owner, McpTool tool, IReadOnlyDictionary<string, string> values)
    {
        lock (state.Gate)
        {
            if (pending != null || Occupied || operation != null) return ToolOutcome.Busy;
            var definition = ToolRegistry.Find(ToolRegistry.External)!;
            if (connected == null || !connected.Catalog.Tools.Contains(tool) ||
                Resolve(owner, definition) is not { } name || Permission(owner, definition.Id) != ToolPermission.Ask)
                return ToolOutcome.Blocked;
            var arguments = tool.Arguments(values);
            var scope = $"{connected.Address}\nServer · {connected.Server}\nTool · {tool.Name}";
            return Admit(new(owner, name, definition, scope, arguments) { External = tool }).Outcome;
        }
    }

    private bool Authorized(ToolApproval request, IMcpSession session, CancellationTokenSource stop) =>
        !stop.IsCancellationRequested && server == session && !state.Stopping && !models.LocalOnly &&
        Permission(request.Agent, request.Tool.Id) == ToolPermission.Ask;

    public async Task<ToolResult> ApproveCallAsync(Guid id)
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        ToolApproval request;
        IMcpSession session;
        lock (state.Gate)
        {
            if (pending is not { External: not null } item || item.Id != id || server == null || operation != null)
                return new(ToolOutcome.Stale);
            if (!Authorized(item, server, stop)) return Finish(item, ToolOutcome.Revoked);
            session = server;
            calling = request = item;
            pending = null;
            operation = stop;
        }

        var dispatched = false;
        var outcome = ToolOutcome.Revoked;
        string? output = null;
        try
        {
            var catalog = await session.ListAsync(stop.Token).ConfigureAwait(false);
            Task<McpResponse>? call = null;
            lock (state.Gate)
            {
                if (Authorized(request, session, stop) && catalog.Tools.Any(t =>
                    t.Name == request.External!.Name && t.Definition == request.External.Definition))
                {
                    dispatched = true;
                    call = session.CallAsync(request.External!.Name, request.Preview, stop.Token);
                }
                else Disconnect();
            }
            if (call != null)
            {
                var reply = await call.ConfigureAwait(false);
                output = reply.Text;
                outcome = reply.Failed ? ToolOutcome.Failed : ToolOutcome.Completed;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Disconnect();
        }
        lock (state.Gate)
        {
            if (!Authorized(request, session, stop))
            {
                output = null;
                outcome = dispatched ? ToolOutcome.Uncertain : ToolOutcome.Revoked;
            }
            calling = null;
            operation = null;
            return Finish(request, outcome, output);
        }
    }
}
