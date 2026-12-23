using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Application.Engine;

public sealed class PluginManager
{
    private readonly ExecutionState state;
    private readonly IModelManager models;
    private readonly IToolManager tools;
    private readonly IGmail? gmail;
    private CancellationTokenSource? operation;
    private ToolAgent? owner;
    private string preview = "";

    internal PluginManager(ExecutionState state, IModelManager models, IToolManager tools, IGmail? gmail)
    {
        this.state = state;
        this.models = models;
        this.tools = tools;
        this.gmail = gmail;
    }

    public bool Configured => gmail?.Configured == true;
    public string? Account { get { lock (state.Gate) return gmail?.Account; } }
    public bool Working { get { lock (state.Gate) return operation != null; } }
    public bool Allowed(ToolAgent agent) => !models.LocalOnly && !state.Stopping &&
        tools.Permission(agent, ToolRegistry.External) == ToolPermission.Ask;

    public string Preview(ToolAgent agent)
    {
        lock (state.Gate) return owner == agent && Allowed(agent) ? preview : "";
    }

    internal void Block(ToolAgent agent)
    {
        lock (state.Gate) if (owner == agent) Clear();
    }

    internal void Invalidate(bool reset)
    {
        lock (state.Gate) if (reset || owner is { } agent && !Allowed(agent)) Clear();
    }

    public void Clear()
    {
        lock (state.Gate)
        {
            owner = null;
            preview = "";
            _ = operation?.CancelAsync();
        }
    }

    public bool CanConfigure => gmail != null && !Configured;
    public string Configure(string path)
    {
        lock (state.Gate)
        {
            if (!CanConfigure || Working || state.Stopping) return "Setup unavailable.";
            try { gmail!.Configure(path); }
            catch { return "Choose a trusted Desktop app JSON from Google Cloud on a local drive. Web app credentials cannot be used."; }
            return "Setup complete. Select Connect to sign in with Google.";
        }
    }

    public string Disconnect()
    {
        lock (state.Gate)
        {
            Clear();
            try { gmail?.Forget(); }
            catch { return "Could not remove the saved connection. Check folder access and try again."; }
            return "Disconnected on this PC. To revoke access at Google, remove NervOS in your Google Account connections.";
        }
    }

    public Task<string> ConnectAsync(bool approved) => RunAsync(approved, null, "");
    public Task<string> SearchAsync(ToolAgent agent, string account, string query, bool approved) =>
        RunAsync(approved, agent, query, account);

    private async Task<string> RunAsync(bool approved, ToolAgent? agent, string query, string? account = null)
    {
        using var work = new CancellationTokenSource(TimeSpan.FromMinutes(agent == null ? 3 : 1));
        lock (state.Gate)
        {
            if (gmail == null || !Configured || !approved || Working || state.Stopping || models.LocalOnly ||
                Account != account || agent != null && (account == null || !Allowed(agent.Value) || !GmailSearch.Valid(query)))
                return "Check the account, agent and permissions, then try again.";
            operation = work;
            owner = agent;
            preview = "";
        }
        try
        {
            var login = agent == null ? await gmail.ConnectAsync(work.Token).ConfigureAwait(false) : null;
            var result = agent != null ? await gmail.SearchAsync(query, work.Token).ConfigureAwait(false) : "";
            lock (state.Gate)
            {
                work.Token.ThrowIfCancellationRequested();
                if (state.Stopping || models.LocalOnly || Account != account || agent != null && !Allowed(agent.Value))
                    return "Access changed. Nothing was imported.";
                if (login != null)
                {
                    login.Save();
                    return "Connected. Choose an agent and search your inbox.";
                }
                preview = result;
                return result.Length == 0 ? "No matching messages. Try a different search." : "Preview ready. Nothing has been sent to a model.";
            }
        }
        catch (OperationCanceledException) { return "Stopped or timed out. No results imported."; }
        catch (GmailQueryException) { return "Google rejected this search. Try a simple topic or in:inbox."; }
        catch (GmailAuthorizationException)
        {
            return agent == null ? "Google sign-in did not complete. Allow read access and try again." :
                "Google could not verify access. Disconnect and connect Gmail again.";
        }
        catch { return "Gmail is unavailable. Check the network, Google app setup and local storage, then try again."; }
        finally { lock (state.Gate) operation = null; }
    }
}
