# 0008 | In-process agent engine

**Context.** Phase 12 separates the responsibilities of the former WritingSession. Built-ins and configured profiles share a single reviewed execution path. The desktop must work offline and retain the existing cancellation and privacy guarantees.

**Decision.** Construct one [AgentEngine](../../src/NervOS.Application/Engine/AgentEngine.cs) at desktop startup. Presentation code consumes [IAgentEngine](../../src/NervOS.Application/Engine/IAgentEngine.cs). Agent, model and task managers share one admission gate. Only the task consumer can use the internal native host. A host invocation selects exactly one provider using the approved destination. Core owns dispatch permission and terminal outcome rules.

The engine publishes ordered notifications containing task ID, recorded stage, failure category and active count. A missing stage indicates a failed storage transition. Subscriber callbacks run separately from execution. A slow callback can delay other notifications. SQLite history remains authoritative and events never reconstruct or retry work. There is no durable event delivery guarantee.

**Alternatives.** A second executable would require new authentication, transport, storage ownership and shutdown rules. Separate locks for each manager would complicate the ordering of cancellation, revocation and dispatch. Neither is needed for this phase.

**Consequences.** One worker, four admitted requests, per-user storage and current tray behavior remain. Approved profile instructions are immutable. A queued document is rejected if the profile no longer permits documents at dispatch. Model checks cannot install late results after suspension or shutdown. There is no new schema, external endpoint, tool execution, plugin host, scheduling or change to the lifetime of the application.

**Checks.** T01, T05–T11, T12–T20 and T23–T24. See [testing](../testing.md#phase-12-engine-checks). No prior decision is superseded.
