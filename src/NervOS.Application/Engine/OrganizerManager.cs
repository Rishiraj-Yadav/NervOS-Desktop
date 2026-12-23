using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Application.Engine;

internal sealed partial class ToolManager
{
    private IFilePlan? undo;
    private bool moving;
    private long moveGeneration;

    public bool CanUndo { get { lock (state.Gate) return undo != null && !moving; } }
    private bool MayMove => Permission(ToolAgent.Organizer, ToolRegistry.Organize) == ToolPermission.Ask;

    public ToolResult Organize(string[] paths)
    {
        long start;
        lock (state.Gate)
        {
            if (pending != null || Occupied) return new(ToolOutcome.Busy);
            if (!MayMove || paths.Length is < 1 or > OrganizerPolicy.Limit) return new(ToolOutcome.Blocked);
            start = revision;
        }
        var plan = organizer!.Prepare([.. paths]);
        lock (state.Gate)
        {
            if (start != revision || Occupied || pending != null || !MayMove) return new(ToolOutcome.Stale);
            return ReviewMoves(plan);
        }
    }

    public ToolResult RequestUndo()
    {
        lock (state.Gate)
        {
            if (pending != null || Occupied) return new(ToolOutcome.Busy);
            if (!MayMove || undo == null) return new(ToolOutcome.Blocked);
            return ReviewMoves(undo);
        }
    }

    private ToolResult ReviewMoves(IFilePlan plan) =>
        Admit(new(ToolAgent.Organizer, OrganizerPolicy.Name, ToolRegistry.Find(ToolRegistry.Organize)!,
            plan.Scope, plan.Preview)
        { Plan = plan });

    private ToolResult ApplyPlan(ToolApproval request, long generation)
    {
        bool Authorized()
        {
            lock (state.Gate) return generation == moveGeneration && MayMove;
        }
        MoveReport report;
        try
        {
            report = request.Plan!.Apply(Authorized);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            report = new("Couldn’t confirm the final locations. Check the folder before trying again.", 0, 1, null);
        }
        lock (state.Gate)
        {
            moving = false;
            if (report.Moved > 0 && Authorized()) undo = report.Undo;
            var outcome = report.Moved == report.Total ? ToolOutcome.Completed :
                report.Moved == 0 ? ToolOutcome.Failed : ToolOutcome.Partial;
            return Finish(request, outcome, report.Message);
        }
    }
}
