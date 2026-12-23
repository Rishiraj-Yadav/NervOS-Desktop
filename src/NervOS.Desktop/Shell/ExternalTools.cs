using System.Windows;
using NervOS.Application.Engine;
using NervOS.Core.Agents;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    public sealed class ExternalField(McpField spec, Action edited)
    {
        public McpField Field { get; } = spec;
        private string valueText = "";
        public string Value
        {
            get => valueText;
            set
            {
                if (valueText == value) return;
                valueText = value ?? "";
                edited();
            }
        }
        public bool FreeText => Field.Options.Count == 0;
        public bool Pick => !FreeText;
        public IReadOnlyList<string> Options { get; } = spec.Required ? spec.Options : ["", .. spec.Options];
    }

    private Choice externalAgent = new(null);
    private McpTool? externalTool;
    private ToolAgent ExternalOwner => new(externalAgent.Template, externalAgent.Agent?.Id, externalAgent.Agent?.Version ?? 0);
    public Choice ExternalAgent
    {
        get => externalAgent;
        set
        {
            if (value == null || externalAgent == value || Busy) return;
            externalAgent = value;
            ResetFields();
            Refresh();
        }
    }
    public string ServerAddress { get; set; } = "";
    public bool ModernProtocol { get; set; }
    public bool ContactingServer { get; private set; }
    public bool CallingTool { get; private set; }
    public McpConnection? Server => session.Mcp.ConnectedServer;
    public bool HasServer => Server != null;
    public bool NeedsServer => !HasServer;
    public bool CanConnectServer => Idle && !LocalOnly && !ChangingPrivacy;
    public string ServerMessage { get; private set; } = "";
    public string FieldMessage { get; private set; } = "";
    public string ServerSummary => Server is { } s ?
        $"{s.Server}   ·   MCP {s.Version}   ·   {s.Catalog.Tools.Count} available" +
        (s.Catalog.Unsupported > 0 ? $"   ·   {s.Catalog.Unsupported} unsupported" : "") : "Disconnected";
    public bool HasExternalTool => ExternalTool != null;
    public bool ExternalAccess => session.Tools.Permission(ExternalOwner, ToolRegistry.External) == ToolPermission.Ask;
    private bool ExternalBlocked => externalAgent.Agent?.Options.Blocked.HasFlag(BlockedTools.External) == true;
    public string ExternalMode => ExternalBlocked ? "External tools are off in this agent’s Advanced settings." : externalAgent.Agent?.Enabled == false ? "Enable this agent to use tools." :
        ExternalAccess ? "Ask before each call" : "External tools blocked";
    public string ExternalAction => ExternalAccess ? "Block for this agent" : "Ask every time";
    public bool CanSetExternal => Idle && !ExternalBlocked && externalAgent.Agent?.Enabled != false && !LocalOnly;
    public bool CanReviewCall => CanSetExternal && HasExternalTool && HasServer && !WaitingForTool && ExternalAccess;
    public bool ShowExternalLink => PendingTool?.IsExternal ?? session.Tools.Decisions.FirstOrDefault()?.ToolId == ToolRegistry.External;
    public IReadOnlyList<ExternalField> ExternalFields { get; private set; } = [];
    public McpTool? ExternalTool
    {
        get => externalTool;
        set
        {
            if (value == null || value == externalTool || Server?.Catalog.Tools.Contains(value) != true) return;
            externalTool = value;
            ResetFields();
            Refresh();
        }
    }

    private void ClearFieldError()
    {
        if (FieldMessage.Length == 0) return;
        FieldMessage = "";
        PropertyChanged?.Invoke(this, new(nameof(FieldMessage)));
    }

    private void ResetFields()
    {
        FieldMessage = "";
        ExternalFields = externalTool?.Fields.Select(f => new ExternalField(f, ClearFieldError)).ToArray() ?? [];
    }

    private void SyncExternal()
    {
        if (externalTool != null && !HasServer)
        {
            externalTool = null;
            ResetFields();
        }
    }

    public void SetExternalPermission()
    {
        if (!CanSetExternal) return;
        session.Tools.SetPermission(ExternalOwner, ToolRegistry.External, ExternalAccess ? ToolPermission.Denied : ToolPermission.Ask);
        ResetFields();
        Refresh();
    }

    public async Task ConnectServerAsync()
    {
        if (!CanConnectServer || HasServer) return;
        ServerAddress = ServerAddress.Trim();
        if (McpPolicy.Endpoint(ServerAddress) == null)
        {
            ServerMessage = "Use http://127.0.0.1:port/path with a port from 1024 to 65535. Leave out keys and query strings.";
            Refresh();
            return;
        }
        Busy = ContactingServer = true;
        ServerMessage = "Checking the server and listing its tools…";
        Refresh();
        try
        {
            var address = ServerAddress;
            var modern = ModernProtocol;
            var ok = await session.Mcp.ConnectAsync(address, modern);
            if (ok && Server is { } connected)
            {
                externalTool = connected.Catalog.Tools.FirstOrDefault();
                ResetFields();
                ServerMessage = externalTool == null ? "No compatible tools found. This version supports simple text, number and choice fields." : "";
            }
            else ServerMessage = "Couldn’t load tools. Check the server, address and protocol. Only local Streamable HTTP servers without sign-in are supported.";
        }
        finally { Busy = ContactingServer = false; Refresh(); }
    }

    public void DisconnectServer()
    {
        session.Mcp.Disconnect();
        ServerMessage = "Disconnected. Connect again to load a fresh list of tools.";
        Refresh();
    }

    public bool ReviewExternal()
    {
        if (!CanReviewCall || externalTool == null) return false;
        try
        {
            var outcome = session.Mcp.ReviewCall(ExternalOwner, externalTool, ExternalFields.ToDictionary(f => f.Field.Name, f => f.Value));
            if (outcome == ToolOutcome.Pending)
            {
                ResetFields();
                ShowDecision(new(outcome), externalTool.Name);
                return true;
            }
            FieldMessage = "Check the agent’s access and finish any pending approval first.";
        }
        catch (ArgumentException ex) { FieldMessage = ex.Message; }
        finally { Refresh(); }
        return false;
    }

    private async Task SendExternalAsync(ToolApproval request)
    {
        Busy = CallingTool = true;
        CenterMessage = "Checking the tool and waiting for a response…";
        Refresh();
        try
        {
            var result = await session.Mcp.ApproveCallAsync(request.Id);
            ToolOutput = result.Output ?? "";
            CenterMessage = result.Outcome switch
            {
                ToolOutcome.Completed => "Tool finished. The response below comes from the external server.",
                ToolOutcome.Failed => "The server reported a tool error. Check the response before trying again.",
                ToolOutcome.Uncertain => "The tool may have run. Check the server before trying again. NervOS did not retry.",
                _ => "Nothing sent to the tool. The connection, permission or tool changed. Reconnect and review again."
            };
        }
        finally { Busy = CallingTool = false; Refresh(); }
    }
}

public partial class MainWindow
{
    private void OpenExternal(object sender, RoutedEventArgs e)
    {
        if (sender == AgentExternal)
        {
            if (LiveRow(sender)?.Card is not { } card) return;
            Writing.ExternalAgent = card.Choice;
        }
        SwitchPanel(ExternalPanel);
        if (Writing.HasServer) ExternalPicker.Focus();
        else ServerInput.Focus();
    }
    private async void ConnectServer(object sender, RoutedEventArgs e) => await Writing.ConnectServerAsync();
    private void DisconnectServer(object sender, RoutedEventArgs e) => Writing.DisconnectServer();
    private void SetExternalPermission(object sender, RoutedEventArgs e) => Writing.SetExternalPermission();
    private void ReviewExternal(object sender, RoutedEventArgs e)
    {
        if (Writing.ReviewExternal()) ShowCenter(sender, e);
    }
}
