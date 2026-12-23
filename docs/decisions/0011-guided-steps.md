# 0011 | Guided multi-step runs

**Context.** Phase 15 adds multi-step execution for one agent. Every model request still needs a separate review, immutable input, an authorized connection, a queue slot and at most one submission. Output remains data. The Phase 13 local tools and Phase 14 file moves retain their own permission and approval boundary.

**Decision.** [StepPlan](../../src/NervOS.Core/Agents/StepPlan.cs) defines three ordered tasks per built-in text agent. The first uses the standard instructions and any concise preference. The next two use fixed instructions for that agent. Only the previous successful result becomes the next input. A response cannot add steps, choose an agent or run a tool.

[IStepRunner](../../src/NervOS.Application/Engine/StepRunner.cs) shares TaskManager's admission gate, sequential worker and four-slot queue. One guided run can be open alongside ordinary tasks. A waiting step holds no queue slot. The engine claims a unique review ID with consent and checks the original connection revision. A full queue leaves the step waiting for another explicit action. Queued and active steps support targeted cancellation. A saved success produces the next review or finishes the run. Failure, uncertain outcome, changed authority, removal of the pending input result or excessive next-input length stops progression. Save failure uses the existing in-memory result recovery path.

Navigation clears the consent control. Returning to the run displays the frozen text, unaffected by later draft edits. Closing a completed run releases its in-memory state. Suspend or quit invalidates the pending review. Restart never reconstructs or submits a step.

**Alternatives.** A single approval for several requests could disclose an unseen output. Storing pending input and resuming on launch would extend the lifetime of private content. Adding a second consumer would undermine ordering and cancellation. This design keeps the established task boundary.

**Consequences.** Up to three requests can be billed per run. Results, including intermediate outputs, are saved separately. The [GuidedSteps migration](../../src/NervOS.Infrastructure/Persistence/Migrations/20261220142845_GuidedSteps.cs) adds nullable task metadata for grouping, labels and lookup after restart. A pre-upgrade backup is created for existing profiles. Earlier builds refuse the upgraded schema. No new provider, plugin, service, package or installer change.

**Checks.** See [Phase 15 checks](../testing.md#phase-15-guided-runs). Extends 0008 and preserves 0009 and 0010.
