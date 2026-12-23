using NervOS.Core.Agents;

namespace NervOS.Application.Ports;

public interface ICompanionClient
{
    Task<ICompanionChannel> OpenAsync(CompanionAddress address, CancellationToken token);
}

public interface ICompanionChannel : IDisposable
{
    bool IdleEnded => false;
    Task SendAsync(Guid session, string action, Guid? task, string? value, CancellationToken token);
    Task<AppFrame> ReceiveAsync(CancellationToken token);
}

public sealed record AppFrame(int Version, Guid Session, string Kind, string Name, string Scope,
    Guid? TaskId = null, int Sequence = 0, int Percent = 0, string? Result = null)
{
    public override string ToString() => Kind;
}
