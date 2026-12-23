using NervOS.Core.Agents;

namespace NervOS.Core.Writing;

public static class ExecutionPolicy
{
    // Admission captures the exact reviewed version. Later instruction edits apply to future
    // tasks, but revoking an input permission must prevent a waiting document from leaving.
    public static bool AllowsDispatch(Review review, AgentProfile? current) =>
        review.Agent == null ? current == null :
        current is { Enabled: true } && current.Id == review.Agent.Id &&
        (review.SourceName == null || current.AllowDocuments);

    public static Stage Outcome(Failure failure) => failure switch
    {
        Failure.None => Stage.Completed,
        Failure.Cancelled => Stage.Cancelled,
        Failure.Timeout or Failure.Uncertain or Failure.Server or Failure.Network or Failure.Malformed or Failure.Overloaded => Stage.Interrupted,
        _ => Stage.Failed
    };
}
