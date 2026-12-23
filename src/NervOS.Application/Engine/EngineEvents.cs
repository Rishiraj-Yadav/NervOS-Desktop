using NervOS.Core.Writing;

namespace NervOS.Application.Engine;

/// <summary>A null stage indicates a failed durable transition. Reload history for authoritative state.</summary>
public sealed record EngineEvent(Guid TaskId, Stage? Stage, Failure Failure, int ActiveCount);

internal sealed class EngineEvents
{
    private readonly Queue<(EngineEvent Change, Action<EngineEvent> Listeners)> pending = [];
    private bool delivering;
    internal event Action<EngineEvent>? Changed;

    // Publish in mutation order. Never invoke arbitrary observers inside the engine gate.
    public void Publish(EngineEvent change)
    {
        if (Changed is not { } listeners) return;
        lock (pending)
        {
            pending.Enqueue((change, listeners));
            if (delivering) return;
            delivering = true;
            _ = Task.Run(Deliver);
        }
    }

    private void Deliver()
    {
        while (true)
        {
            (EngineEvent change, Action<EngineEvent> listeners) next;
            lock (pending)
            {
                if (!pending.TryDequeue(out next)) { delivering = false; return; }
            }
            foreach (Action<EngineEvent> listener in next.listeners.GetInvocationList())
            {
                try { listener(next.change); }
                catch (Exception) { /* A view failure must not alter task execution or suppress other views. */ }
            }
        }
    }
}
