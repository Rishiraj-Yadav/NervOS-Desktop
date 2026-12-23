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

Phase 12 introduces the [in-process engine](decisions/0008-engine.md). Desktop startup supplies the store, credentials, provider and document adapters. The shell uses the application interface for agent management, model configuration, task control, results and document operations. The application owns the native host. Views cannot dispatch a provider request through the engine without a single-use review.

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
5. For a document, recheck that the saved profile still permits document input. Transition to Running and record dispatch admission before invoking the chosen adapter once. Release coordination before awaiting remote I/O. A change after admission may race a provider call. Signal cancellation where applicable and never claim remote work has stopped.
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

## Local tool requests

[Decision 0009](decisions/0009-tools.md) adds IToolManager to the in-process engine. Core defines the registry and eligibility rules. Application owns per-agent access, pending authority and decisions. Infrastructure performs user-selected local import. Desktop displays the request in Activity. Agent reload, suspension and shutdown invalidate authority under the shared gate. These operations have no provider access, model task, durable output or extra worker.

## File Organizer

The offline File Organizer uses the Phase 13 approval slot and its own identity. It stays out of model selection, model execution and the task database. [Decision 0010](decisions/0010-organizer.md) describes the user-selected batch, single-use decision, protected Windows moves and independently reviewed undo. Existing tool settings never grant move permission.

## Guided multi-step execution

[Decision 0011](decisions/0011-guided-steps.md) adds one in-memory run to the existing task manager. The review for the current step is distinct from ordinary draft review and local tool approval. Each accepted step is an ordinary queued task with additional grouping metadata. Only a successfully stored output can supply the next review. A run can wait for consent while the worker accepts unrelated tasks. No model call or local tool runs on an automatic transition.

## MCP gateway

[Decision 0012](decisions/0012-mcp.md) adds an outbound MCP client to the same process. Application exposes IMcpGateway, implemented by the tool manager. Core validates endpoint and scalar arguments. Infrastructure owns Streamable HTTP, message parsing and schema conversion. Desktop provides the connection form and Phase 13 review. The MCP server runs separately under user control. A call occupies the shared tool operation slot, uses no model task and grants no other capability.

## Task Manager and monitoring

See [decision 0013](decisions/0013-monitor.md). Core evaluates limits. The engine admits 1–4 active tasks and runs one eligible model request at a time. Paused tasks keep their place relative to other eligible work. Held requests can be cancelled or revoked. Each resume passes through the ordinary dispatch checks. The Infrastructure adapter reads Windows counters on demand. The shell samples only while the monitor is visible and keeps usage refresh separate from the editable policy form. A chat message uses the same immutable review and single-use authorization as a conventional task.

## E1 registry

AgentEngine exposes IAgentRegistry. Its identity index follows the current immutable profile collection. Resolve computes readiness and holds under the execution gate. Inspect combines that state with the caller's task metadata grouped by instance key, current review state and version-specific tool decisions. Desktop uses this projection for cards, profiles and Task Manager. Activity and Results use the same keys. No polling of model endpoints or loading of result bodies is required.

The worker and displayed positions share the hold predicate. Held items retain order but take no eligible position. The original admission and dispatch checks still apply. See [decision 0014](decisions/0014-registry.md).

## E2 guided setup

Desktop maps the editor fields to Core AgentOptions. AgentManager validates and versions these options with the existing custom profile. The model worker checks shared usage, then usage grouped by profile GUID, before reserving a call. The reviewed profile and latest persisted profile both constrain queued work. ToolRegistry checks each tool against the current profile before ToolManager applies session permissions. See [decision 0015](decisions/0015-create.md).

## E3 local application

[Decision 0016](decisions/0016-local-app.md) adds a session-only companion to the agent registry. Core validates the address and text. Application owns the challenge, immutable review, capability checks and single attempt. Infrastructure handles pinned TLS framing and the SQLite attempt record. Desktop owns the interaction. The app supplies no native model, tool owner or executable extension.

The gateway reserves the worker under the native admission gate when the queue is empty. Native work admitted during this time counts the reservation against capacity and waits until the external attempt finishes. The native host is unchanged. Suspend, shutdown and local-only revoke the channel. The example runs independently only on user request.

## E4 Python integration

[Decision 0017](decisions/0017-python-sdk.md) extends the existing companion channel. Core names two fixed scopes. Application maps the current accepted task to its external ID and gates one cancellation request. Infrastructure starts a single pending read while idle and reuses it for the next exchange. The visible shell checks for a closed channel or unexpected data on refresh. Offline metadata conveys no permission. The SDK runs in the developer’s own process.

## E5 local discovery

[Decision 0018](decisions/0018-local-discovery.md) keeps the E3/E4 gateway authoritative. Windows Infrastructure opens existing mappings read-only on explicit refresh. Application validates, removes address conflicts and sorts the snapshot. The shell offers address selection only. Isolated startup omits real discovery. Tests supply a unique private prefix. No database or worker change.

Windows registrations use 16 names from `Local\NervOS.Apps.v1.0` through `Local\NervOS.Apps.v1.15`. Publish one zero-padded 512-byte block with UTF-8 `1|name|address` and no other fields. Both values follow the [v1 contract](local-app.md). Create a new slot exclusively and keep the handle until connection or shutdown. A snapshot never opens a connection.

## E6 agent packages

[Decision 0019](decisions/0019-agent-packages.md) uses the native model path. Core validates a bounded manifest and defines the capability ceiling. Application checks review, model policy, package identity and settings under the existing engine lock. Infrastructure reads one local file and persists the original normalized definition alongside the profile in one SQLite insert. Desktop uses the guided editor for instance overrides. No execution host, new worker or network call is involved in installation.

## E7 template catalog

[Decision 0020](decisions/0020-template-catalog.md) adds an offline catalog of embedded manifests and explicitly saved originals. Both feed the existing native profile installer. Core compares versions and capabilities. Application checks identity, dependencies and the current profile revision under the engine gate. SQLite saves the candidate and one displaced version atomically. No new worker, service, network adapter or executable plugin is involved.

## E8 guided workflows

[Decision 0021](decisions/0021-workflows.md) adds a read-only unified diff projection to the existing tool gate. LocalDocuments freezes one user-selected file. ToolManager checks permissions and invokes PatchSummary after approval. The desktop offers explicit copy into the draft. StepPlan validates and copies user instructions, and StepRunner creates each review from its original plan and pinned connection. No tool can schedule a review or call a model.

## E9 remote agents

[Decision 0022](decisions/0022-remote-agents.md) extends the outbound companion client. A separate remote test route requires explicit network consent. Local discovery cannot produce a remote candidate. Pin and destination identify the agent. The same pinned stream carries the challenge, pairing, preflight and each approved attempt. Application caps the session independently of the two-minute review clock, checks authority again before sending and discards late results. The single worker, native credential boundary and usage accounting remain unchanged.

## E10 plugins

[Decision 0023](decisions/0023-plugins.md) adds an in-process connection manager. Desktop provides the user gesture, Application binds the search to account and agent, and Infrastructure performs authorized Google requests. After a preview, the normal native review and sequential queue remain the only model path.
