# Desktop architecture | v0.1.0

Design baseline for the approved MVP. The Windows process owns the UI, queue and database lifetime. A profile is reusable configuration. A task is one reviewed submission. A result is one saved output. A connection identifies the destination and access method. None of these objects is a running AI model.

## Compile-time dependencies

~~~text
Desktop --------> Application --------> Core
   |                  ^
   +----> Infrastructure --------------> Core
~~~

Desktop references Infrastructure only to wire concrete adapters at startup. Presentation code uses Application contracts. Infrastructure implements interfaces defined by Application. Core has no project references, no database attributes and no UI types. Test projects may reference their subjects. Reject circular references and alternate routes from a view to the database or model.

| Owner | Responsibility | Boundary example |
|---|---|---|
| Core | Profile constraints, state transitions, consent rules | A terminal task cannot resume |
| Application | User operations, queue coordination, cancellation, dispatch checks | SubmitReviewedTask, CancelTask, OpenResult |
| Infrastructure | SQLite transactions, provider requests, key protection, local files | Save result and terminal state atomically |
| Desktop | View state, human decisions, tray, dialogs, activation | Display a preview, pass back an explicit decision |

## Startup and shutdown

[Decision 0007](decisions/0007-lifecycle.md) describes the M5 queue bound, Windows tray, sign-in shortcut, notification fallback and shutdown deadlines.

1. Acquire per-user instance ownership before migrations. A second launch activates the existing shell or reports a startup conflict. Ignore unsolicited paths and commands from activation messages.
2. Open per-user storage, verify schema compatibility and migrate safely. On failure block task processing and expose recovery guidance. Preserve the old database.
3. Reconcile stale active records before starting the single consumer. Load preferences and profiles. Open onboarding or Home. The application should start offline.
4. Keep blocking extraction, SQLite writes and network waits off the WPF dispatcher. Deliver immutable view updates on the dispatcher. Dispose subscriptions when a view closes.
5. Window close can hide to tray. Explicit quit stops admission, confirms active work, requests cancellation and drains writes within a bounded interval. After abnormal termination startup reconciliation covers unfinished work.

## One submission

1. Read selected content once within limits. Build a preview from the exact instructions, task, content, connection revision and model that will be sent. Do not include paths or provider keys in the prompt.
2. A review has a single-use ID and a memory-only immutable payload. Editing any field discards approval. Run atomically claims the review under the coordinator. Duplicate UI events return the same task. Reject stale reviews.
3. Persist only safe metadata and a Queued event before publishing to the in-memory FIFO. If enqueue fails mark Interrupted and discard payload. Missing memory after a crash is never reconstructed from disk.
4. A single consumer claims the oldest queued task. Serialize cancel, disable, connection changes, local-only changes and dispatch admission. Recheck current permission, model, credential availability and connection revision. Reject stale authority before any request. Ordinary profile edits apply to future tasks. Disable or removal cancels waiting work for that profile.
5. Transition to Running and record dispatch admission before invoking the chosen adapter once. Release coordination before awaiting remote I/O. A change after admission may race a provider call. Signal cancellation where applicable and never claim remote work has stopped.
6. Save a successful result and Completed event in one transaction, then notify. On save failure keep output available for manual rescue while the session lasts. Never mark an unsaved response complete. Release temporary inputs on every terminal path.

## State transitions

| From | Allowed next states | Condition |
|---|---|---|
| Draft / Review | Draft, Review, Queued or discarded | Memory only until reviewed Run |
| Queued | Running, Cancelled, Failed, Interrupted | Claim, cancellation, invalid permission or lost input |
| Running | Cancelling, Completed, Failed, Interrupted | Cancel, durable success, known failure or uncertain outcome |
| Cancelling | Cancelled, Interrupted | Local cancellation settles or ownership is lost |
| Completed, Failed, Cancelled, Interrupted | None | Run Again starts a fresh reviewed task |

Use conditional writes on expected state. If cancellation wins before completion, reject late results. If completion commits first, show the saved result. Restart converts Queued, Running and Cancelling to Interrupted in one transaction. No implicit retries. Timeout after dispatch is uncertain. Local cancellation never guarantees absence of remote charges.

See [provider contract](providers.md), [data contract](database.md), [security](security.md) and [tests](testing.md).
