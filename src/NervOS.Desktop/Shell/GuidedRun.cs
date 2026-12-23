using System.Windows;
using System.Windows.Controls;
using NervOS.Application.Engine;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Desktop.Shell;

public sealed partial class WritingViewModel
{
    public sealed record StepRow(string Name, string Status, Guid? Result)
    {
        public bool Saved => Result.HasValue;
    }

    private bool submittingStep;
    private Guid? approvedStep;
    public StepRun? Guided { get; private set; }
    public bool HasRun => Guided != null;
    public bool OfferRun => BuiltIn && !HasRun;
    public bool RunFinished => Guided?.Finished == true;
    public bool MayStopRun => Guided is { Finished: false, Stage: not RunStage.Stopping } && !submittingStep;
    public bool ReviewingStep => Guided?.Pending != null;
    public bool StepConsent
    {
        get => approvedStep != null && approvedStep == Guided?.Pending?.Id;
        set
        {
            approvedStep = value ? Guided?.Pending?.Id : null;
            PropertyChanged?.Invoke(this, new(nameof(CanApproveStep)));
        }
    }
    public bool CanApproveStep => StepConsent && Idle && !Full && !submittingStep;
    public string PlanSummary => string.Join("   →   ", StepPlan.For(current.Template).Select(s => s.Name));
    public string RunName => Guided?.Template.Describe().Name ?? "";
    public string RunLink => Guided == null ? "" : $"Multi-step run   ·   {RunName}   ·   {RunProgress}";
    public string RunProgress => Guided == null ? "" : Guided.Stage switch
    {
        RunStage.Completed => "Completed",
        RunStage.Stopped => "Stopped",
        RunStage.Stopping => "Stopping…",
        _ => $"Step {Guided.Index + 1} of {Guided.Plan.Count}   ·   {CurrentStepStatus}"
    };
    private string CurrentStepStatus => Guided?.Stage switch
    {
        RunStage.Review => "Waiting for you",
        RunStage.Active => History.FirstOrDefault(e => e.Id == Guided.ActiveTask)?.Status ?? "Starting…",
        RunStage.Stopping => "Stopping…",
        _ => "Stopped"
    };
    public string StepHeading => Guided == null ? "" : $"Review step {Guided.Index + 1}   ·   {Guided.Plan[Guided.Index].Name}";
    public string StepAction => Guided == null ? "" : $"Run step {Guided.Index + 1} only";
    public string StepSource => (Guided?.Index == 0 ? "A copy of your draft" : "Saved result from the previous step") +
        (Guided?.Pending?.SourceName is string name ? $" · {name} (file name stays local)" : "");
    public string StepDisclosure => Guided?.Connection.Target.Local == true
        ? "Only this step goes to Ollama on this PC. Each result is saved in Results."
        : "The cloud provider may retain the text and charge for each step. Each result is saved on this PC.";
    public string StepMessage => Guided?.Stage switch
    {
        RunStage.Completed => "All steps finished. Open any saved result below. Closing this run keeps your results.",
        RunStage.Stopped when Guided.Failure == Failure.Cancelled => "Run stopped. A request already sent may still be billed. Saved results remain available.",
        RunStage.Stopped when Guided.Failure == Failure.Limit => "A step reached its text limit. Use a shorter excerpt in a new task.",
        RunStage.Stopped when Guided.Failure == Failure.Stale => "The connection or previous result changed. Start a new run to continue.",
        RunStage.Stopped => Explain(Guided.Failure),
        RunStage.Review when Full => QueueSummary,
        RunStage.Review => "Resume from Activity any time before sleep or exit.",
        RunStage.Active => "Track this task in Activity. Stopping cannot undo a request already sent.",
        RunStage.Stopping => "Waiting for cancellation. A submitted step may still be processed or billed.",
        _ => ""
    };
    public IEnumerable<StepRow> StepRows
    {
        get
        {
            if (Guided is not { } run) yield break;
            for (var i = 0; i < run.Plan.Count; i++)
            {
                Guid? saved = i < run.Results.Count ? run.Results[i] : null;
                var available = saved != null && Results.Any(r => r.Id == saved);
                var status = saved != null ? available ? "Saved" : "Result unavailable" :
                    i == run.Index ? CurrentStepStatus : run.Finished ? "Skipped" : "Up next";
                var step = run.Plan[i];
                var title = step.Name;
                if (step.Custom && step.Instruction.Length > 0)
                {
                    title = step.Instruction.Split(['\r', '\n'], 2)[0];
                    if (title.Length > 64) title = title[..(char.IsHighSurrogate(title[63]) ? 63 : 64)] + "…";
                }
                yield return new($"{i + 1}    {title}", status, available ? saved : null);
            }
        }
    }

    private void SyncRun()
    {
        Guided = session.Steps.Current;
        if (approvedStep != Guided?.Pending?.Id) approvedStep = null;
    }

    public bool StartSteps(string[]? instructions = null)
    {
        if (!OfferRun || !Managing) return false;
        DiscardReview();
        if (instructions != null && !Review.IsPlainText(draft))
        {
            Message = "Use plain text up to 20,000 characters. Remove hidden formatting characters before review.";
            Refresh();
            return false;
        }
        if (!Ready || Target == null || !session.Steps.Start(current.Template, Target, draft, sourceName, Concise, instructions))
        {
            Message = !Ready ? "Choose a verified model in Connection settings before a multi-step run." :
                "Enter 1 to 20,000 characters of nonblank text.";
            Refresh();
            return false;
        }
        Message = "";
        Refresh();
        return true;
    }

    public async Task ApproveStepAsync()
    {
        if (!CanApproveStep || Guided?.Pending is not { } review) return;
        submittingStep = true;
        approvedStep = null;
        Refresh();
        var admission = await Task.Run(() => new { Completion = session.Steps.ApproveAsync(review.Id, true) });
        submittingStep = false;
        Refresh();
        var reply = await admission.Completion;
        if (reply is { Failure: Failure.Storage, Text: { } output })
        {
            rescued.Enqueue(output);
            ShowRescue();
        }
        await Reload();
        if (reply.Failure == Failure.None && reply.TaskId is Guid id && !Options.MuteNotifications)
            ResultReady?.Invoke(id);
    }

    public async Task StopStepsAsync()
    {
        if (Guided is not { } run || !MayStopRun) return;
        approvedStep = null;
        await Task.Run(() => session.Steps.Stop(run.Id));
        await Reload();
    }

    public void CloseSteps()
    {
        if (Guided is not { Finished: true } run) return;
        session.Steps.Dismiss(run.Id);
        Refresh();
    }
}

public partial class MainWindow
{
    private void StartSteps(object sender, RoutedEventArgs e)
    {
        if (Writing.StartSteps()) ShowSteps(sender, e);
    }

    private void ShowSteps(object sender, RoutedEventArgs e)
    {
        if (!Writing.HasRun) return;
        SwitchPanel(StepsPanel);
        StepBack.Focus();
    }

    private async void ApproveStep(object sender, RoutedEventArgs e)
    {
        await Writing.ApproveStepAsync();
        if (StepsPanel.IsVisible)
        {
            Page.ScrollToTop();
            StepBack.Focus();
        }
    }

    private async void StopSteps(object sender, RoutedEventArgs e) => await Writing.StopStepsAsync();

    private void CloseSteps(object sender, RoutedEventArgs e)
    {
        Writing.CloseSteps();
        StartWriting(sender, e);
    }

    private async void OpenRelated(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Application.Ports.Entry entry })
            await ActivateResultAsync(entry.Id);
    }

    private async void OpenStepResult(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: WritingViewModel.StepRow { Result: Guid id } })
            await ActivateResultAsync(id);
    }
}
