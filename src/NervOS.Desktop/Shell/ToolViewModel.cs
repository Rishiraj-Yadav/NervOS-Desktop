using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    private Choice toolChoice = new(null);
    private ToolDefinition selectedTool = ToolRegistry.All[0];
    private ToolAgent Owner => new(toolChoice.Template, toolChoice.Agent?.Id, toolChoice.Agent?.Version ?? 0);
    public string ToolOwner => toolChoice.ToString();
    public IReadOnlyList<ToolDefinition> Tools { get; } = ToolRegistry.All.Where(t => t.Id is not (ToolRegistry.Organize or ToolRegistry.External)).ToArray();
    public ToolDefinition SelectedTool
    {
        get => selectedTool;
        set
        {
            if (value == null || value == selectedTool || !Tools.Contains(value)) return;
            selectedTool = value;
            ToolMessage = "";
            Refresh();
        }
    }
    public bool TextTool => !SelectedTool.RequiresDocument;
    public string ToolText { get; set; } = "";
    public string ToolMessage { get; private set; } = "";
    public ToolApproval? PendingTool => session.Tools.Pending;
    public bool WaitingForTool => PendingTool != null;
    public bool ShowOrganizerLink => PendingTool?.Agent.IsOrganizer ?? session.Tools.Decisions.FirstOrDefault()?.Agent.IsOrganizer == true;
    public bool HasDecisions => session.Tools.Decisions.Count > 0;
    public bool NoToolActivity => !WaitingForTool && !HasDecisions;
    public bool ShowPreview => PendingTool?.Preview.Length > 0;
    public bool CanConfigure => toolChoice.Agent == null || ToolRegistry.CanUse(toolChoice.Agent, SelectedTool);
    private ToolPermission Access => session.Tools.Permission(Owner, SelectedTool.Id);
    public bool CanRequest => Idle && CanConfigure && !WaitingForTool && Access != ToolPermission.Denied;
    public bool PatchTool => SelectedTool.Id == ToolRegistry.Patch;
    public string ImportNotice => PatchTool
        ? "Choose one local UTF-8 .diff or .patch file up to 20,000 characters. Choosing imports a private preview before approval."
        : SelectedTool.Id == ToolRegistry.Metadata
        ? "Choose one local PDF or TXT up to 10 MB. NervOS checks its name, type and size without reading the contents."
        : "Choosing a file imports text locally before review. Choose one text PDF or UTF-8 TXT up to 10 MB, 50 pages and 20,000 characters.";
    public string RequestLabel => !TextTool ? "Choose file…" : Access == ToolPermission.Allowed ? "Run locally" : "Request approval";
    public string PermissionLabel => PatchTool && !CanConfigure ? "Code change review is only available for built-in text agents." :
        !CanConfigure ? toolChoice.Agent?.Enabled == false ? "Enable this agent to use tools." :
        SelectedTool.RequiresDocument && toolChoice.Agent?.AllowDocuments == false ?
        "Document access is off. Edit the agent to allow documents." :
        "This tool is off. Edit the agent and open Advanced to enable it." : Access switch
        {
            ToolPermission.Allowed => "Allowed for each input you choose this session",
            ToolPermission.Ask => "Ask every time",
            _ => "Denied"
        };

    public bool FromWorkflow { get; private set; }
    public string ToolsBackLabel => FromWorkflow ? "← Back to workflow" : "← Agent details";

    public void OpenTools(Choice choice, bool fromWorkflow = false)
    {
        FromWorkflow = fromWorkflow;
        if (toolChoice != choice) ToolText = "";
        toolChoice = choice;
        ToolMessage = "";
        Refresh();
    }

    public void SetAccess(ToolPermission permission)
    {
        if (Busy) return;
        var before = PendingTool;
        var saved = session.Tools.SetPermission(Owner, SelectedTool.Id, permission);
        ToolMessage = !saved ? "Permission unavailable. Check the agent and tool." :
            before != null && !WaitingForTool ? "Permission updated. The pending request was revoked." : "Permission saved for this session.";
        Refresh();
    }

    public async Task<bool> RequestToolAsync(string input)
    {
        if (!CanRequest) return false;
        var owner = Owner;
        var tool = SelectedTool;
        Busy = true;
        ToolMessage = TextTool ? "Checking permission…" : "Importing the selected document locally…";
        Refresh();
        try
        {
            var result = await Task.Run(() => session.Tools.Request(owner, tool.Id, input));
            if (result.Outcome is not (ToolOutcome.Pending or ToolOutcome.Completed))
            {
                ToolMessage = result.Outcome == ToolOutcome.Blocked && !tool.RequiresDocument
                    ? "Enter 1 to 20,000 characters of nonblank text." : "Request unavailable. Check permissions and pending approvals.";
                return false;
            }
            if (!tool.RequiresDocument) ToolText = "";
            ToolMessage = "";
            ShowDecision(result, tool.Name);
            return true;
        }
        catch (DocumentException ex) { ToolMessage = ex.Message; return false; }
        finally { Busy = false; Refresh(); }
    }

    public bool CenterOpen { get; private set; }
    public string CenterLabel => WaitingForTool ? "Approval Center   ·   1 pending" : "Approval Center   ·   0 pending";
    public string CenterMessage { get; private set; } = "";
    private string toolOutput = "";
    public string ToolOutput
    {
        get => toolOutput;
        private set { toolOutput = value; patchInput = null; }
    }
    public bool HasToolOutput => ToolOutput.Length > 0;
    public IEnumerable<string> RecentDecisions => session.Tools.Decisions.Select(d =>
    {
        var name = d.Agent.IsOrganizer ? OrganizerPolicy.Name : d.Agent.Id == null ? d.Agent.Template.Describe().Name :
            session.Agents.Profiles.FirstOrDefault(p => p.Id == d.Agent.Id)?.Name ?? "Removed agent";
        var action = d.Restoring ? "Undo move" : ToolRegistry.Find(d.ToolId)?.Name;
        return $"{d.Time:t}   ·   {name}   ·   {action}   ·   {d.Outcome}";
    });

    public void OpenCenter(bool open)
    {
        CenterOpen = open;
        if (!open) ToolOutput = CenterMessage = "";
        Refresh();
    }

    public async Task DecideToolAsync(ToolApproval request, bool approve)
    {
        if (Busy || PendingTool?.Id != request.Id) return;
        if (request.IsExternal && approve)
        {
            await SendExternalAsync(request);
            return;
        }
        if (request.Agent.IsOrganizer && approve)
        {
            Busy = true;
            CenterMessage = "Moving files…";
            Refresh();
            try
            {
                var result = await Task.Run(() => session.Tools.Decide(request.Id, true));
                ShowDecision(result, request.AgentName);
                CenterMessage = result.Outcome switch
                {
                    ToolOutcome.Completed => "Done. Check the new locations below.",
                    ToolOutcome.Partial => "Some files moved. Check each location below.",
                    ToolOutcome.Failed => "Move stopped. Check the details below.",
                    _ => "This preview expired. Choose the files again."
                };
            }
            finally { Busy = false; Refresh(); }
            return;
        }
        var decision = session.Tools.Decide(request.Id, approve);
        ShowDecision(decision, request.Tool.Name);
        if (decision.Changes is { } changes && request.Patch is { } input)
        {
            patchInput = (request.Agent.Template, input);
            CenterMessage = $"Files in diff: {changes.Files}   ·   Lines added: {changes.Added}   ·   Lines removed: {changes.Removed}";
        }
        else if (request.Patch != null && decision.Outcome == ToolOutcome.Failed)
            CenterMessage = "Couldn’t read the changes. Choose a complete unified text diff with file headers and matching line counts.";
        if (request.Agent.IsOrganizer) CenterMessage = "Cancelled. No files moved.";
        Refresh();
    }

    private void ShowDecision(ToolResult result, string toolName)
    {
        CenterOpen = true;
        ToolOutput = result.Output ?? "";
        CenterMessage = result.Outcome switch
        {
            ToolOutcome.Completed => $"{toolName} completed locally. Closing this panel clears the output.",
            ToolOutcome.Denied => "Request denied. The tool did not run.",
            ToolOutcome.Pending => "",
            _ => "This request is no longer available."
        };
    }
}
