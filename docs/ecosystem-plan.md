# NervOS ecosystem | Implementation plan

**E1–E9 implemented in source.** See [Connect an app](local-app.md) and [decision 0016](decisions/0016-local-app.md). See [guided setup](ux.md#e2-guided-setup) and [decision 0015](decisions/0015-create.md). See [verification](status.md) and [decision 0014](decisions/0014-registry.md). The assessment and findings below describe the pre-E1 baseline. E4 adds the [Python SDK](../sdk/python/README.md) and [optional cancellation](decisions/0017-python-sdk.md). E5 adds [local discovery and adapters](local-discovery.md) under [decision 0018](decisions/0018-local-discovery.md). E6 adds [local .nervos packages](packages.md) under [decision 0019](decisions/0019-agent-packages.md). E7 adds the [offline catalog, updates and rollback](catalog.md) under [decision 0020](decisions/0020-template-catalog.md). E8 adds [custom guided workflows and local change review](workflows.md) under [decision 0021](decisions/0021-workflows.md). E9 adds [temporary remote text agents](remote-agents.md) under [decision 0022](decisions/0022-remote-agents.md).

**Original recommendation — start with one agent registry and one profile.** The first delivery should let someone find the same agent in My Agents, Task Manager, Activity and Results, understand whether it can run, and recover from a problem. Do this with existing native agents before accepting new sources. Keep the current engine and the five main navigation destinations.

See the [review commands and evidence](status.md). This is a proposal based on the working tree over `a5d844c`, including uncommitted work through the monitors. The supplied ecosystem examples are design goals. [Verified state](status.md) distinguishes source features from the older Phase 8 internal installer. The milestone IDs below are proposed planning IDs. They do not change the approved [MVP](../MVP-PLAN.md) or authorize new trust boundaries.

## What exists and what remains

| User goal | Current source | Gap to the proposed experience |
|---|---|---|
| Create an agent | **Working.** Three built-in text assistants, editable custom profiles, model choice, instructions, optional documents, duplication, disable and removal. [Agent manager](../src/NervOS.Application/Engine/AgentManager.cs) | Guided setup, icon choice, capability selection, independent limits and a single profile route. File Organizer is a specialized built-in. |
| Run and recover work | **Working.** WPF, per-user SQLite, protected remembered credentials, cloud and local adapters, one sequential model worker with 1–4 total slots, review, cancel, tray, history and offline results. [Engine](../src/NervOS.Application/Engine/AgentEngine.cs) | No generic external task contract, remote status reconciliation or independently hosted execution. Live offline Ollama qualification T10 remains pending. |
| Use tools safely | **Working within a fixed set.** Phase 13 registers text statistics, file metadata and document extraction. Session permissions, single-use approval and revocation exist. Phase 14 adds reviewed moves and undo. [Tool definitions](../src/NervOS.Core/Agents/ToolRegistry.cs) | No general Gmail, calendar, GitHub, web or arbitrary folder authority. Persistent scoped grants and account connectors need separate design. |
| Complete multiple steps | **Partial.** Phase 15 offers three-step plans for the built-ins. Each step requires its own review. [Step runner](../src/NervOS.Application/Engine/StepRunner.cs) | No custom workflow builder, model-directed actions, autonomous loops or unattended runs. |
| Connect services | **Working for tools.** Phase 16 lists and invokes reviewed tools from one trusted loopback MCP server per session. Local-only blocks MCP. [Gateway](../src/NervOS.Application/Engine/McpGateway.cs) | A tool server does not register an agent. No external agent pairing, compatible task API, framework adapters, Python or JavaScript SDK, remote agent or general discovery. Ollama discovery finds models. |
| Monitor agents | **Partial.** Task Manager, profiles, transient reviewed chat, task actions, machine CPU, RAM and GPU where available, usage, shared budgets, deadlines and queue holds. [Monitor decisions](decisions/0013-monitor.md) | No reliable per-agent CPU/RAM in the shared runtime, provider invoice, independent per-agent spending cap, durable conversation memory or scheduler. Cloud estimates use a shared user-entered rate pair. |
| Install and share | **Pending.** Existing built-ins can be copied. | No package format, publisher or version trust, installation, instance management, update, rollback, catalog of installable agents, online store, publisher portal or qualified executable isolation. |

The supplied roadmap's first four items have working implementations of limited scope. Retain those and extend them where a user journey needs it. The first missing common dependency is item 5, the unified registry.

## First milestone — one consistent agent identity

### Findings to address before adding sources

| Priority and trigger | Source evidence and consequence | Smallest acceptance check |
|---|---|---|
| High migration risk. Change a built-in display name or add another source with a matching label. | [BrowseViewModel.cs lines 69–70](../src/NervOS.Desktop/Shell/BrowseViewModel.cs#L69), [TaskManager.cs line 43](../src/NervOS.Application/Engine/TaskManager.cs#L43) and [WritingStore.cs lines 141–143](../src/NervOS.Infrastructure/Persistence/WritingStore.cs#L141) use custom IDs but fall back to names for built-ins. A future rename could split usage and history. This is a design risk, with no evidence of current data loss. | Rename display labels in a fixture. Recreate a removed profile under the same name. Old results, permissions and estimates must stay with the correct identities. |
| Status ambiguity. Fail a task while keeping the model available. | [MonitorViewModel.cs lines 51–64](../src/NervOS.Desktop/Shell/MonitorViewModel.cs#L51) labels every row Native and can show Failed after work ends. A user cannot distinguish a broken connection from the previous task outcome. | Both views show Ready, Idle and Last task failed. View details opens that task. Disconnecting the model changes readiness only. |
| Queue ambiguity. Pause A, queue A, then queue B. | [AgentEngine.cs lines 71–72](../src/NervOS.Application/Engine/AgentEngine.cs#L71) numbers all queued tasks while [TaskManager.cs line 135](../src/NervOS.Application/Engine/TaskManager.cs#L135) dispatches the first eligible task. Position alone can suggest a held task runs next. | A shows Paused and the reason. B runs first. Resume restores eligibility in original order. Cancelling A causes zero submissions for it. |
| Inconsistent management. Open an agent from search, its card and Task Manager. | [Navigation](../src/NervOS.Desktop/Shell/Navigation.cs) and [manager actions](../src/NervOS.Desktop/Shell/AgentTasks.cs) use separate details and profile routes. Hard-coded actions become misleading for agents with fewer controls. | Every route resolves the same profile and available actions. Back restores the query, scroll position, keyboard focus and unsent draft. |

### Implementation order for the first delivery

1. **E1a · Characterize the existing app.** Seed a temporary database with all built-ins, two custom agents, a renamed and removed agent, old and current results, usage, a blocked permission and interrupted work. Capture expected IDs, labels, counts and totals. Add tests for the four rows above. Keep File Organizer's tool decisions distinct from model tasks.
2. **E1b · Build a read-only registry in Application.** Project existing profiles, templates and File Organizer through one query. Core defines stable instance ID, origin, runtime, configuration, supported actions and reasons for unavailable actions. Use existing custom GUIDs and fixed IDs for built-ins. Keep Built-in and Custom as useful native subtypes. No schema change or dispatch changes in this step. Compare old and new projections on the same fixture.
3. **E1c · Switch one view at a time.** Move My Agents, search, Task Manager, profile, Activity and Results to the query. Resolve actions by ID again at execution. Never use row text as authority. Maintain one set of action rules in Application with final engine checks. Keep the old view path available during comparison. Remove it after parity checks.
4. **E1d · Persist stable references only when required.** Use an additive migration, verified backup and explicit mapping of historically known built-in labels. Preserve task IDs, version snapshots, legacy labels, results and usage. Keep unmapped history readable and unattached. Never merge records by similar names or assign old permissions to a new agent. Reconcile counts and money before switching writes. Test interrupted upgrades and newer-schema refusal.
5. **E1e · Close the milestone.** Verify zero extra model or tool calls from browsing, no dropped draft, identical old result access, accurate queue holds, one active worker and no duplicate approval. Exercise T02, T03, T06, T09, T16–T20, T23 and TM-01–TM-06 from [testing](testing.md). Record screenshots and any remaining failures in status. No external integration is needed for this milestone.

## What the user should see

Keep **Home · My Agents · Activity · Results · Settings**. Home summarizes work that needs attention, running tasks, today's completed tasks and estimated cost. Each figure opens the matching filtered view. Show an empty-state action instead of a dashboard of zeros for a new user.

**My Agents → Add agent** becomes the main entry point. Keep Create agent one click away. Add each additional choice only when its whole journey works. Expose advanced connection settings on demand.

| Choice | Plain-language journey | When something goes wrong |
|---|---|---|
| Create an agent | Start blank or use a template → name and purpose → choose model and instructions → optional tools and limits → review and save → try a task | Keep entered values. Offer Connect model or Save for later with Needs setup. Saving never runs a task. |
| Install from a file | Choose a .nervos file → inspect author, version, instructions, connections and access → choose model and permissions → create an instance | Explain incompatible versions, unsupported tools and unverified origin. Reject unsafe content before any changes. |
| Browse templates | Search the bundled catalog → see what the template does and what it needs → use the same setup as file installation | Show missing requirements and how to resolve them. Keep existing instances usable offline. |
| Connect an existing agent | Choose a supported local agent or paste a compatible address → test identity and abilities → confirm pairing → review first task | Show Offline, Access expired or Unsupported version with a next action. Disconnect removes NervOS access and leaves the outside application alone. |

**One profile everywhere.** Show the name, source, where it runs and a primary action such as Run, Finish setup, Review request or Reconnect. Put uncommon actions in More. Keep the same keyboard-accessible menu as right-click. Distinguish Remove instance, Disconnect and Uninstall package. State exactly what will remain before confirmation.

Example of the information hierarchy, using illustrative text only:

~~~text
Research Assistant                          [Run task] [More]
Connected · Runs in another app on this PC
Connection   Online          Current work   Idle
Last task    Failed          [View what happened]

Overview    Tasks    Tools    Usage    Permissions
NervOS can send tasks and read progress.
This app does not support cancellation.
~~~

Show memory controls only if supported. Explain transient chat where users write messages. Label usage as measured, reported by the external app, estimated or unavailable. Show who controls spending. A blank reading must never become a zero charge. Prefer inline fixes over modal errors. Preserve focus after asynchronous updates and announce changes once. At narrow widths move secondary columns into details. Test long names, scaling, both themes, high contrast and keyboard-only completion.

## Delivery sequence after E1

Prioritize a working local connection to an existing agent, the main missing use case in the supplied proposal. Package installation can progress independently after E2 if external connectivity remains out of scope. These are separate deliverables. Each must pass its own checks before another milestone depends on it.

| Order and dependency | Scope and user benefit | Acceptance test before expanding |
|---|---|---|
| **E2 · Improve Create** after E1 | Reuse the editor for a short guided setup. Group model selection and instructions. Put optional tools, icon, document access and limits under Advanced. Explain shared defaults. Allow stricter instance call, timeout and spending limits. Keep session grants visibly temporary. | A beginner creates a working assistant without entering technical IDs. Duplicates share no grants, history or private inputs. Both shared and instance caps apply at dispatch. A missing price never silently bypasses a budget. |
| **E3 · Connect one compatible local app** after E1–E2 and boundary approval | Define a versioned capability contract. Begin with an explicitly entered, compatible loopback task API in a user-run app. Test, pair, submit one reviewed text task, follow progress, save a result and disconnect. Keep the existing native host unchanged. | Use a synthetic companion. Reject changed identity, incompatible versions, redirects, stale grants and duplicate submissions. Show unavailable cancel when unsupported. A lost acknowledgement stays Outcome unknown. Restart causes no replay. |
| **E4 · Python integration** after E3 | Build one Python SDK and example around the same contract. Explain how to start the developer's own app, pair it and send a first task. Provide a compatibility test for independent developers. | A sample agent can accept, report, finish and handle supported cancellation. Rejected pairing sends no input. A stopped app shows Offline. A reconnected app cannot claim another agent's results. |
| **E5 · Local discovery and adapters** after E3–E4 | List only explicitly registered or supported apps on user-requested refresh. Separate model runtimes, external tools and agents. Add JavaScript, framework and documented API adapters individually after the generic contract is stable. | A discovery result has no execution authority. No indiscriminate process or port scan, script launch or automatic pairing. Verify capability and privacy tests per adapter. Unsupported apps get clear guidance. |
| **E6 · Install declarative packages** after E2 and package policy approval | Define a versioned data-only .nervos format and export a sanitized template. Validate locally, show the complete permissions and instructions, create separate configured instances and support removal. | Install twice with different models and permission choices. No shared grants, costs or history. Reject unsafe archives, unknown required capabilities and incompatible versions atomically. Export contains no keys, selected paths, private history or grants. |
| **E7 · Bundled catalog and updates** after E6 | Begin with a small offline template library in Add agent. Add search, categories, requirements, installed versions, permission differences and rollback. Use the same installer for bundled and local files. | Upgrade one instance while a second stays pinned. New permissions require fresh review. Failed updates keep the old version usable. Removing an instance retains saved results. Block package removal while dependents remain unless explicitly resolved. |
| **E8 · Expand useful tools and guided workflows** after E2, independent of E3–E7 | Add one narrowly scoped read-only integration first. Extend guided steps to user-defined plans with bounded inputs and clear previews. For example, a user selects a repository and pull request, reads approved data, reviews what goes to the model and saves a report. | No automatic transfer of a tool result to a model. Posting a comment requires a separate preview of destination and exact text. A malicious document, tool response or model output cannot grant permission or trigger a write. |
| **E9 · Remote agents** after E3–E5 and separate network approval | Add explicit remote destinations with authenticated identity, scoped access, protected credentials, expiry, revocation and a clear data-leaving-device notice. Explain the remote operator's control and billing. | Local-only prevents discovery, tests and dispatch. Test expired credentials, changed endpoints, revocation mid-task, disconnection and late completion with fake transports. No automatic fallback. |

### Shared data and execution rules

- **Instance** identifies what the user runs. Keep its stable ID when renamed. Store source, version, model preference and references to any package or connection separately. A connected instance may have no model information. Display source independently from management level. A discovered app is only a candidate until paired.
- **Package** identifies a reusable definition by publisher, package ID and immutable version. Separate user overrides from package defaults. Reject executable entries, scripts, unsafe paths, duplicate names, excessive decompression and unknown schema versions. Treat instructions and descriptions as untrusted text. A declared publisher name alone earns no verification badge.
- **Connection** identifies the external party and its approved scope. An address or name alone cannot prove identity. Pair using an expiring challenge with explicit confirmation, pin the authenticated identity, and require reapproval after a change. Store secrets outside the registry. Block external agents in local-only mode until an approved policy can establish locality. Never forward provider keys. A connected agent may have independent access outside NervOS.
- **Task, execution attempt and result** remain distinct. Preserve existing task IDs and immutable review snapshots. Add an external correlation ID and terminal status only for external attempts. Reject events for the wrong connection, stale sequence or completed task. Reconcile known task IDs read-only when supported. Distinguish cancellation requested from confirmed cancellation. An uncertain submission is never automatically resent.
- **Permissions** apply to a particular instance, tool, resource scope and operation. Allow only the intersection of supported abilities and current user policy. Changes in authority invalidate affected approvals. Existing instruction edits keep the already reviewed payload intact. Recheck document access, connection identity, limits and cancellation before dispatch. External self-reported usage is separate from measured native totals. Only promise enforcement over operations NervOS mediates.

### Later decisions requiring separate scope

The [repository rules](../AGENTS.md) and [MVP exclusions](../MVP-PLAN.md) remain active. The approved MCP extension covers tools only. Before implementing new boundaries, agree on the affected behavior and record a decision with threat model, data retention, failure handling and tests. Do not infer approval from this plan.

| Future capability | Prerequisites and safe stopping point |
|---|---|
| Scheduling and automation | Start with user-triggered saved routines that still require review. Unattended execution requires changed approval and lifecycle rules, expiry, missed-run behavior, quotas, duplicate protection, emergency stop and visible audit history. Keep scheduling off under current rules. |
| Memory | Keep the existing transient chat until users can opt into specific retained facts per instance, inspect and delete them, and review any reuse before sending. Never silently include past conversations. |
| Executable third-party packages | Keep imports declarative. Require independently qualified isolation for files, network, process control, dependencies, resource ceilings and credential mediation, plus integrity, revocation, updates and rollback. A separate Python process alone provides insufficient protection. |
| Public marketplace | A separate product decision after E6–E7. Require a publisher portal, submission review, verified identity, signed versioned packages, search, distribution, revocation, reporting, moderation, incident recovery and an offline policy. A declarative-only marketplace could precede executable isolation if separately authorized. |

## Regression and recovery checklist for every delivery

1. Start from a recorded working tree and isolated synthetic baseline. Verify clean startup and upgrades from the immediately prior schema and older fixtures. Keep the current implementation usable while testing each replacement. Do not dual-dispatch real work.
2. Preserve the layer boundaries in [architecture](architecture.md). Core owns rules, Application owns use cases, Infrastructure owns persistence and transports, Desktop owns interaction. Keep one WPF process, one sequential worker and one reviewed model submission per task. Retain the existing tool approval boundary.
3. Run the full Release build, unit and integration suite, formatting and whitespace checks. Check EF model parity for schema work. Repeat native creation, local-only, cloud consent, document handling, File Organizer undo, MCP approval, guided steps, queue races, tray exit, interruption and result deletion. Use synthetic providers. Check sensitive markers stay out of diagnostics.
4. Walk through Create, Install or Connect as applicable using the keyboard and a narrow window. Verify cancel, retry after a known refusal, offline recovery, long lists, light and dark mode, high contrast and 100%, 150% and 200% scaling. Measure time to first useful result separately from provider latency against the existing ten-minute target. Ask a first-time tester to explain where work runs, what will be sent and how to stop it.
5. Block rollout on missing results, mixed identities, changed totals, extra submissions, broken consent or inaccessible essential actions. Disable the new route while retaining the prior compatible path. For migration failure stop writes, preserve recovery material and follow [database recovery](database.md). Never open an upgraded database in an incompatible older build or silently restore over newer work.
6. Record exact commands, evidence, skips and limitations in [status](status.md). Live provider checks require separate authorization. Installer qualification remains a separate [release](release.md) exercise, including T21–T22.

**First implementation request to take forward** — E1a and E1b as a small, reviewable change. Demonstrate parity on current data before changing navigation, storage or agent execution.
