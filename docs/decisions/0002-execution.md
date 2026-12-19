# 0002 | Execution lifetime

**Context.** A user needs continued work with a hidden window and a clear way to stop. Work after sign-out or full exit is outside the approved MVP.

**Decision.** One process per Windows user, one in-memory FIFO consumer, durable task state and tray ownership. Serialize admission, cancellation and finalization. Keep the dispatcher responsive and do not hold locks over provider I/O.

**Alternatives.** A service or separate engine adds installation, process identity and IPC concerns. Parallel generation complicates cancellation, capacity and cost tracking. Defer these until real requirements justify them.

**Consequences.** A crash loses queued inputs. Persist Interrupted on recovery. An uncertain external call must never be replayed. Review this decision before unattended scheduling or parallel execution. See T06, T08 and T16–T20.
