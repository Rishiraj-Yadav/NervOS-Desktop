using NervOS.Application.Ports;
using NervOS.Core.Writing;

namespace NervOS.IntegrationTests;

internal sealed class ControlledCloud : ICloud
{
    public int Checks;
    public int Submissions;
    public TimeSpan Elapsed { get; private set; }
    public Review? Submitted { get; private set; }
    public Failure CheckFailure { get; set; }
    public TaskCompletionSource<Failure>? PendingCheck { get; set; }
    public CancellationToken CheckToken { get; private set; }
    public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource<Reply> Response { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<Failure> TestAsync(string key, Destination target, CancellationToken token)
    {
        Interlocked.Increment(ref Checks);
        CheckToken = token;
        return PendingCheck?.Task ?? Task.FromResult(CheckFailure);
    }

    public async Task<Reply> WriteAsync(string key, Review review, CancellationToken token)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        Interlocked.Increment(ref Submissions);
        Submitted = review;
        Started.TrySetResult();
        // Deliberately allow late delivery after a cancellation.
        try { return await Response.Task.ConfigureAwait(false); }
        finally { Elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(started); }
    }
}
