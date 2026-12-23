using NervOS.Application.Ports;
using NervOS.Core.Writing;

namespace NervOS.Application.Engine;

// Only the task manager receives a host. Desktop cannot execute a review directly.
internal interface IAgentHost
{
    Task<Reply> ExecuteAsync(Review review, string? key, CancellationToken token);
}

internal sealed class NativeAgentHost(ICloud cloud, ILocalModels? local) : IAgentHost
{
    public Task<Reply> ExecuteAsync(Review review, string? key, CancellationToken token)
    {
        if (review.Connection.Target.Local)
            return local?.GenerateAsync(review, token) ?? Task.FromResult(new Reply(Failure.LocalUnavailable));
        return string.IsNullOrWhiteSpace(key) ? Task.FromResult(new Reply(Failure.MissingKey))
            : cloud.WriteAsync(key, review, token);
    }
}
