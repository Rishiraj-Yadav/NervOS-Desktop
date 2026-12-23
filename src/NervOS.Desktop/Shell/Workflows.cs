using System.Windows;
using System.Windows.Controls;
using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    public sealed class WorkflowStep(string instruction)
    {
        public string Instruction { get; set; } = instruction;
        public string Label { get; internal set; } = "";
    }

    private (Template Agent, DocumentInput File)? patchInput;
    public bool HasPatch => patchInput != null;
    public bool CanUsePatch => HasPatch && Managing && !HasRun && !Unsaved;
    public string PatchHelp => HasRun ? "Close the current run before starting a workflow." :
        !Managing || Unsaved ? "Finish editing or recover your result before starting a workflow." :
        "Check for private code and secrets. Copying opens an editable draft. Nothing is sent until you approve a step.";
    public IReadOnlyList<WorkflowStep> Workflow { get; private set; } = Starter();
    public bool CanAddStep => Workflow.Count < StepPlan.MaxSteps;
    public bool CanRemoveStep => Workflow.Count > 2;
    private static WorkflowStep[] Starter() =>
    [
        new("Summarize the main changes, their purpose and any open questions. Cite details from the input.") { Label = "Step 1 · Your draft" },
        new("Write a short review report from the summary. Separate known facts, possible risks and suggested checks.") { Label = "Step 2 · Previous result" }
    ];

    internal void ResetPlan()
    {
        Workflow = Starter();
        Message = "";
        Refresh();
    }

    public void ChangeSteps(WorkflowStep? remove)
    {
        if (!OfferRun || !Managing) return;
        var list = Workflow.ToList();
        if (remove == null && CanAddStep) list.Add(new(""));
        else if (remove == null || !CanRemoveStep || !list.Remove(remove)) return;
        for (int i = 0; i < list.Count; i++)
            list[i].Label = i == 0 ? "Step 1 · Your draft" : $"Step {i + 1} · Previous result";
        Workflow = list;
        Message = "";
        Refresh();
    }

    public bool PreviewWorkflow()
    {
        var instructions = Workflow.Select(s => s.Instruction).ToArray();
        if (StepPlan.Custom(instructions) != null) return StartSteps(instructions);
        Message = "Enter a short instruction for every step. Use up to 1,000 characters of plain text per step.";
        Refresh();
        return false;
    }

    public bool UsePatch()
    {
        if (!CanUsePatch || HasDraft || patchInput is not { } patch) return false;
        Current = new(null, patch.Agent);
        sourceName = patch.File.Name;
        sourceBytes = patch.File.Bytes;
        Draft = patch.File.Text;
        OpenCenter(false);
        return true;
    }
}

public partial class MainWindow
{
    private void AddInstruction(object sender, RoutedEventArgs e)
    {
        Writing.ChangeSteps(null);
        WorkflowList.UpdateLayout();
        if (WorkflowList.ItemContainerGenerator.ContainerFromIndex(Writing.Workflow.Count - 1) is FrameworkElement last)
            last.MoveFocus(new(System.Windows.Input.FocusNavigationDirection.First));
    }

    private void RemoveInstruction(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: WritingViewModel.WorkflowStep step })
            Writing.ChangeSteps(step);
    }

    private void ResetInstructions(object sender, RoutedEventArgs e)
    {
        if (Confirm("Replace your workflow instructions with the two example steps?")) Writing.ResetPlan();
    }

    private void PreviewWorkflow(object sender, RoutedEventArgs e)
    {
        if (Writing.PreviewWorkflow()) ShowSteps(sender, e);
        else WorkflowFeedback.BringIntoView();
    }

    private void ReviewPatch(object sender, RoutedEventArgs e)
    {
        Writing.Navigate(false);
        Writing.OpenTools(Writing.Current, fromWorkflow: true);
        Writing.SelectedTool = ToolRegistry.Find(ToolRegistry.Patch)!;
        SwitchPanel(ToolPanel);
        ToolPicker.Focus();
    }

    private void UsePatch(object sender, RoutedEventArgs e)
    {
        if (!Writing.CanUsePatch) return;
        if (Writing.HasDraft)
        {
            if (!Confirm("Replace your current draft and any edits with the reviewed code change?")) return;
            Writing.RemoveDocument();
            Writing.Concise = false;
        }
        if (Writing.UsePatch()) ShowBuilder(sender, e);
    }

    private void ShowBuilder(object sender, RoutedEventArgs e)
    {
        StartWriting(sender, e);
        Builder.IsExpanded = true;
        Dispatcher.InvokeAsync(() => Builder.BringIntoView(), System.Windows.Threading.DispatcherPriority.ContextIdle);
    }
}
