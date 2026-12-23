# MVP verification matrix

Every row is a planned test. Use [status](status.md) for actual results. Unit tests cover policies, integration tests use real temporary SQLite, fake transports and synthetic fixtures. Windows sessions exercise UI, tray, DPAPI and installation. Use a disposable machine for installer checks. Never redirect tests to a real user database.

| ID | Area | Evidence required |
|---|---|---|
| T01 | Dependency rules and startup | Build Release, check project references, run unit and integration tests and launch the shell. Close cleanly. |
| T02 | Settings and migrations | Fresh temporary SQLite, change theme and reopen. Simulate failed migration and newer schema. Preserve existing data. |
| T03 | Shell and sample | Navigate all five entries with keyboard. Sample works offline with zero provider calls and no real history. |
| T04 | Early packaging | Install and remove an internal build on clean Windows without SDK. Open through Start and verify second launch restores the first. |
| T05 | Cloud connection | Missing and invalid keys show actionable errors. Session key disappears after restart. Remembered key is protected. Broken storage requires reconnect. |
| T06 | Consent and duplicates | Cancel review or change text after approval. Assert zero calls until approved again. Double-click the same Run and assert one task and one generation. |
| T07 | Writing and persistence | Compare original and rewrite, then reopen offline. Only generated result persists. Verify copy, confirmed result deletion and history deletion. Record a separately authorized real cloud test. |
| T08 | Failures | Fake refusal, timeout, lost response and failed save. No retry or false completion. Offer manual rescue when text exists. |
| T09 | Agent lifecycle | Create, test, edit, duplicate, disable and delete. New tasks use new settings. Existing results retain their labels. |
| T10 | Local generation | Use an installed local model with external network unavailable and no cloud key. Stop local provider, list no models and verify clear guidance. No fallback. |
| T11 | Privacy | Enable local-only before connection tests, list calls and generation. Reject non-loopback targets and redirects. Instrument the cloud adapter and assert zero calls. |
| T12 | Files | Use synthetic PDF and TXT fixtures and compare exact reviewed content with fake provider input. Changing the original file after review cannot change the payload. |
| T13 | Limits | Exercise just below, exactly at and above file, page, text and model limits. Locked, malformed, image-only and remote files fail before dispatch. |
| T14 | Templates | Verify notes and answer key, document summary with unknowns and a rewrite. Hostile input cannot cause an extra action. Do not grade live prose by exact wording. |
| T15 | Exports | Copy and save TXT and Markdown. Cancel dialog, refuse overwrite, try a source alias, simulate read-only storage. Source remains unchanged. |
| T16 | Queue ordering | Block the first fake call and submit two more. Check FIFO, queue-full behavior, one active call, filter views and queued cancellation with zero dispatch. |
| T17 | Races | Use controlled barriers at dispatch and save. Disable agent, replace or remove connection and change local-only. Test both orderings of cancel vs completion and reject late output. |
| T18 | Tray and activation | Close to tray, finish, activate notification, delete result then activate again. Verify disabled notifications, second launch and startup opt-in. |
| T19 | Recovery | Terminate a test instance with queued, running and cancelling tasks. Reopen, check Interrupted once per task and no replay. Simulate sleep and timeout. |
| T20 | Exit | Check stay in tray, cancel all, explicit quit and bounded shutdown. Surface remote uncertainty and preserve previously saved results. |
| T21 | Release install | Clean x64 Windows with standard user and no developer tools. Verify installer identity, version, launch, offline sample and runtime inclusion. |
| T22 | Upgrade and removal | Upgrade seeded prior build. Verify migration and failure recovery. Test keep-data and remove-data uninstall on separate disposable profiles. Preserve exports. |
| T23 | Accessibility and privacy | Keyboard, focus, high contrast, both themes and scaling at 100%, 150% and 200%. Check synthetic markers against logs, alerts, settings, task data and exports according to retention policy. |
| T24 | Product proof | Perform UX journeys A through E on the candidate. Record time to first useful result and provider latency separately. List failures, skips and unmet release gates. |

## Evidence format

Record milestone and test ID, revision or artifact fingerprint, timestamp, Windows build, command or steps, expected and actual result, pass/fail/skipped, redacted evidence location and follow-up. Use synthetic markers rather than customer data. Record automated counts separately from manual checks. A missing environment or unauthorized live call stays unverified. Do not substitute mock results for live integration evidence.

Boundary checks share the reviewed limits in [security](security.md). Keep variable model content outside deterministic assertions. For a defect, add a reproduction before the fix where practical, rerun it and check the adjacent failure path. See [release](release.md).

## Phase 10 UI regression procedure

Run the commands in [development](development.md) in an interactive Windows session. The focused command after the Release build is

~~~powershell
dotnet test tests/NervOS.IntegrationTests -c Release --no-build --filter 'FullyQualifiedName~RedesignTests|FullyQualifiedName~CandidateAccessibilityTests' --logger 'console;verbosity=detailed'
~~~

[RedesignTests](../tests/NervOS.IntegrationTests/RedesignTests.cs) uses a fresh temporary SQLite database and controlled responses. RenderWorkspace saves WPF client-area PNGs under the integration test output directory in Phase10. Inspect the five destinations and review at requested outer sizes 700 × 460, 1000 × 660 and 1440 × 900. It also exercises the offline welcome, detail navigation, draft retention, search keyboard handling, no matches, a full queue and exact queued filter. The large library fixture loads 10,000 synthetic records, splits reused profile names by ID, checks output exclusion and reset, and bounds the realized rows. Report timings as observations on the test machine.

[CandidateAccessibilityTests](../tests/NervOS.IntegrationTests/CandidateAccessibilityTests.cs) checks WPF layout at 96, 144 and 192 DPI, button text and contrast, field names, sidebar bounds and the system brush overrides. These are separate exercises from physical display scaling, Windows contrast theme changes and screen reader use. Keep live provider, packaging and installer qualification separate.

## Phase 12 engine checks

Run the Release build first. Use the focused command for [policy tests](../tests/NervOS.UnitTests/ExecutionPolicyTests.cs) and [engine tests](../tests/NervOS.IntegrationTests/EngineTests.cs), then run the full suite including WPF and queue races.

~~~powershell
dotnet test NervOS.Desktop.slnx -c Release --no-build --filter "FullyQualifiedName~EngineTests|FullyQualifiedName~ExecutionPolicyTests"
~~~

- T01, T06, T08 and T16–T17. Exercise the application interface with temporary storage and delayed providers. A blocked or throwing observer cannot stall dispatch. Compare ordered, content-free notifications with the recorded events. Reject a review handed to a different engine even with the same stored connection.
- T09, T12, T14 and T17. Hold a first request while a document and a text task wait. Turn off document access and edit instructions. Only the text task can dispatch and it keeps its original reviewed version.
- T05, T10–T11 and T19–T20. Complete outstanding fake model checks after suspend or stop. Reject stale responses, keep local discovery off cloud and reject new checks after shutdown.
- T03, T07, T13, T15, T18 and T23–T24. Use the existing isolated desktop journeys for the visible behavior. Windows automation must target the tab by control type and name because a heading can share its name.

## Phase 13 tool checks

~~~powershell
dotnet test tests/NervOS.IntegrationTests -c Release --filter FullyQualifiedName~ToolTests --no-restore
~~~

[ToolTests](../tests/NervOS.IntegrationTests/ToolTests.cs) uses temporary SQLite storage, synthetic documents and a controlled cloud adapter with zero expected calls.

- T03, T06 and T09. Open an agent, change tool permissions, deny a request, then approve a fresh one. Check the task draft and model consent. Reject unknown tools and subjects, invalid access levels, oversized input and stale profile versions.
- T12–T14. Check document restrictions, metadata without content parsing, invalid paths, replacement of the selected file and replay. Race 16 decisions and require exactly one result.
- T19, T20, T23 and T24. Suspend during a blocked import, stop with a pending request, check permission reset, metadata-only history and zero model calls. Inspect the light and dark WPF PNGs in Phase13 under the integration test output directory.

## Phase 14 organizer checks

~~~powershell
dotnet test tests/NervOS.IntegrationTests -c Release --filter FullyQualifiedName~OrganizerTests --no-restore
~~~

Use [OrganizerTests](../tests/NervOS.IntegrationTests/OrganizerTests.cs) and the [WPF journey](../tests/NervOS.IntegrationTests/OrganizerWindowTests.cs). All moves use a dedicated temporary root, synthetic files and zero provider calls.

- T03, T06 and T09. Check search and directory entry points, blocked access, mandatory approval, denial, revoked and replayed IDs, draft preservation and separate undo approval.
- T12 and T15. Check input bounds, path restrictions, links, unsupported types, existing targets, locks, replaced or edited files, unselected files and conflicts during undo. Interrupt after one move and check that only moved files enter the reverse plan.
- T19, T20, T23 and T24. Check suspend revocation, transient metadata-only decisions and separation from model history. Inspect Phase14 PNGs in the integration test output directory. The WPF test supplies synthetic selections directly after opening the organizer. The native multi-select picker needs separate manual exercise.

## Phase 15 guided runs

~~~powershell
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~StepRunTests|FullyQualifiedName~GuidedRunKeepsLocal|FullyQualifiedName~PreferencesTests'
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
~~~

- T03 and T05–T08. [StepRunTests](../tests/NervOS.IntegrationTests/StepRunTests.cs) exercise three built-in plans and a WPF journey with synthetic responses. Check six Phase15 PNGs in the integration output directory. Confirm explicit consent, unique reviews, frozen text, separate saved results and related-result links. A refused or replayed review must leave the submission count unchanged.
- T10–T14. [LocalModelTests](../tests/NervOS.IntegrationTests/LocalModelTests.cs) use simulated loopback responses. Verify the second prompt and stop after a changed model digest with zero cloud calls. Check source basename propagation and oversized output handling.
- T16–T20. Fill the queue, cancel one guided task alongside unrelated work, deliver late output, switch privacy and connection, delete the pending source, suspend and stop. A timeout, uncertain outcome or save failure must never submit the next request.
- T23 and T24. [PreferencesTests](../tests/NervOS.IntegrationTests/PreferencesTests.cs) rehearse the upgrade from QueueLifecycle, verify the five-migration backup and preserve an older result with null grouping fields. Reopen completed runs as history only. Use temporary roots and fake providers.

## Phase 16 MCP gateway

~~~powershell
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter FullyQualifiedName~McpTests
~~~

- T03, T06, T08 and T09. [Desktop journey](../tests/NervOS.IntegrationTests/McpWindowTests.cs) uses synthetic data in a WPF window. Inspect Phase16 screenshots in the integration output folder. Check field validation, exact review, single approval, visible output, disconnect and draft isolation.
- T11, T19 and T20. [Gateway checks](../tests/NervOS.IntegrationTests/McpTests.cs) exercise privacy changes, stale approvals, suspension, shutdown, changed metadata, profile disable, disconnect before and after submission, duplicate clicks and error handling. Require zero model calls.
- T23 and T24. Verify 2025 and 2026 messages, paginated discovery, typed inputs, JSON and streamed responses, malformed replies and limits. [Loopback test](../tests/NervOS.IntegrationTests/McpLoopbackTests.cs) binds only 127.0.0.1 on a temporary port, uses the production HTTP handler and verifies that a redirect is refused. No third-party process or real credentials required.

## Task Manager regression checks

| ID | Check | Evidence |
|---|---|---|
| TM-01 | Migrate prior queue and guided-step databases, preserve old results, back up original, persist limits | PreferencesTests, QueueTests |
| TM-02 | Extract OpenAI, Gemini including thought tokens, and Ollama usage from synthetic responses | CloudClientTests, LocalModelTests |
| TM-03 | Recheck daily calls, enforce budget allowance, preserve rate snapshot and usage after deletion, block unknown spending | MonitorTests.cs |
| TM-04 | Hold selected agents, allow unrelated work, enforce capacity, cancel, resume, simulate game and battery changes, reject late replies | MonitorTests.cs, LocalModelTests |
| TM-05 | Exercise profiles, six sections, usage, limits, narrow dark layout, chat consent, session clearing and export tracking | ManagerWindowTests.cs, DocumentTests |
| TM-06 | Examine WPF captures with a synthetic database and live Windows counters. Review contrast, wrapping and missing measurements | Monitor folder in integration test output |

Use fake model transports. Manual qualification remains for actual power transitions, different GPU drivers, full-screen games and Explorer selection in a normal profile.

## E1 registry

Run the Release suite with isolated SQLite roots and synthetic providers. Retain T02, T03, T06, T09, T16–T20, T23 and TM-01–06 coverage.

| Check | Expected evidence |
|---|---|
| RG-01 · RegistryTests | Rename, remove and recreate. Preserve original labels and outputs. Keep permission, usage, last outcome and readiness distinct. Browsing adds no submissions. |
| RG-02 · RegistryTests | Pause one agent and run another. Only eligible work has positions. Resume preserves order. Cancel without dispatch. |
| RG-03 · PreferencesTests | Upgrade known and unknown labels, reconcile usage and outputs, roll back collisions, preserve backup and refuse newer schemas. |
| RG-04 · ManagerWindowTests and RedesignTests | Exercise Home filters, profile routes, Back, focus, draft, organizer, narrow layout and targeted cancellation. Inspect synthetic Monitor and Phase10 PNGs under the integration test output. |

## E2 guided setup

Use [AgentSetupTests](../tests/NervOS.IntegrationTests/AgentSetupTests.cs), PreferencesTests and the existing T03, T06, T09, T12–14 and TM-01–06 regressions with synthetic data.

| ID | What to verify |
|---|---|
| E2-01 | Choose a starter in WPF, use a connected model, expand Advanced, save without sending and submit a separately reviewed task. Check compact dark and wide light views. |
| E2-02 | Keep invalid values editable. Save before connecting. Verify persistent settings, denied tools and a copy without prior grants, history, private draft or usage. Check old profile migration defaults. |
| E2-03 | Tighten a queued cap, change the name and delete history. Verify shared and independent call counts and no excess submission. |
| E2-04 | Block insufficient allowance, absent prices and unknown spend. Keep unrelated usage separate until a shared budget applies. |
| E2-05 | Shortest timeout wins. Reject late output. |

Keep tests that drive the real shell in the Windows lifecycle collection so competing windows do not take keyboard focus.

## E3 local application

Use synthetic data only. See [CompanionTests](../tests/NervOS.IntegrationTests/CompanionTests.cs), PreferencesTests and the [manual example](local-app.md).

| ID | Acceptance check |
|---|---|
| E3-01 | Reject alternate hosts, bad ports, credentials, query strings, wrong certificate, version, scope, redirect and changed name before sending text. |
| E3-02 | Expire a challenge and a review. Reject reused sessions, invalid codes, absent consent, changed text and duplicate submissions. |
| E3-03 | Use real loopback TLS with the synthetic word counter. Check input isolation, progress, connected profile and filters, saved result, disconnect and offline retrieval. Inspect WPF captures in E3. |
| E3-04 | Reject wrong session or task, out-of-order sequence, oversized output, missing acknowledgement and late completion after revocation. Keep uncertain outcomes and no replay. |
| E3-05 | Upgrade from E2, preserve old results and backup, interrupt unfinished attempts, serialize native and connected work, keep native usage separate and revoke on shutdown. |

Repeat the full Release suite. Physical keyboard, screen reader, display scaling and first-time user trials require separate evidence.

## E4 Python integration

Use synthetic text and a fresh isolated environment. The opt-in WPF test expects this specific environment under artifacts. From the repository root run

```powershell
python -m venv artifacts/e4/venv
artifacts/e4/venv/Scripts/python.exe -m pip install ./sdk/python
artifacts/e4/venv/Scripts/python.exe -I -m unittest discover -s sdk/python/tests -v
dotnet test NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true
```

- E4-01 · Verify pin and code rejection, invalid frames, replay protection and no handler dispatch before successful pairing.
- E4-02 · Pair the [example](../sdk/python/README.md), approve a task, observe progress and open the saved result.
- E4-03 · Exercise unsupported, mismatched, lost and unsolicited cancellation, successful acknowledgement and completion races.
- E4-04 · Stop the idle example, observe Offline, then pair another instance with the same name. Verify history isolation.
- E4-05 · Run the [standalone compatibility checks](../sdk/python/README.md#check-compatibility-independently) against fresh examples. Use normal mode for the E3 fixture and both modes for Reading Helper.

The default .NET suite omits the separately installed Python journey. With the property enabled, look for PythonSdkDesktopJourney and the E4 PNGs under the integration test output directory.

## E5 local discovery

Run the [E4 setup](#e4-python-integration) first for the manual path. From the repository root, use Windows, Python 3.11+ and Node 22+ for the optional adapter suite.

```powershell
python -m venv artifacts/e5/venv
artifacts/e5/venv/Scripts/python.exe -m pip install "./sdk/python[framework]" ruff
Push-Location sdk/javascript
npm.cmd ci --ignore-scripts
node --test
npm.cmd audit --omit=dev
Pop-Location
artifacts/e5/venv/Scripts/python.exe -I -m unittest discover -s sdk/python/tests -v
artifacts/e5/venv/Scripts/python.exe -I sdk/python/tests/verify_examples.py
dotnet test NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true
```

- E5-01 · Verify explicit refresh, temporary slots, conflicting and malformed names, unsupported endpoints and no reads in local-only mode.
- E5-02 · Select an address without contact, reject stale selections and a changed name, then check that an unpaired listing cannot dispatch.
- E5-03 · Run LocalDiscoveryDesktopJourney with an isolated registration prefix. Check empty list, routes to models and tools, pairing, progress, cancel, saved result, offline and replacement. Inspect light and compact dark PNGs in E5 under the integration test output directory.
- E5-04 · Verify the Runnable receives exactly the approved text once. Check the installed framework with a synthetic local operation.
- E5-05 · Check wrong code, wrong API pin and token, invalid text, redirect, framing, disconnection and a real loopback Node response through the bridge. The optional verifier starts only its example process. Use no live provider or user data.

## E6 agent packages

- E6-01 · Load the [sample](../samples/reading-notes.nervos). Reject malformed content, archive signatures, oversized files, duplicate and unknown keys, unsupported versions, tools, hidden formatting and unsafe paths without writes or dispatch.
- E6-02 · Review a snapshot, replace the file before saving, install twice with different models and permissions, run a fake request and compare identities, task history and usage. Refuse conflicting definitions and capability escalation. Remove one instance and retain the other's configuration and the saved result.
- E6-03 · Check that private strings stop export, editing the preview leaves the original profile intact and existing files cannot be overwritten. Inspect the exported fields.
- E6-04 · Upgrade from ConnectedAttempts and inspect the backup. Refuse cloud installation in local-only mode and force a SQLite abort to verify rollback.
- E6-05 · Run PackageDesktopJourney with an isolated root. Verify the selected model summary and invalidation of review after edits. Inspect light and narrow dark WPF captures under E6. Synthetic paths are supplied at the file picker boundary.

```powershell
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter "FullyQualifiedName~Package|FullyQualifiedName~AgentSetup" --logger trx --results-directory artifacts/e6/targeted
```

## E7 template catalog

- E7-01 · Browse all six embedded templates without a connected model. Search and filter, check an empty result, reset, review and install through the E6 screen. Verify zero model submissions.
- E7-02 · Install two copies. Upgrade one. Verify the second stays pinned and the first keeps its ID, limits, edited instructions and saved result. Check revocation of grants and pending approvals.
- E7-03 · Compare permissions, load a local update, change the file after review, verify changed selections clear review and newly requested access starts off. Reject mismatched publishers, IDs, equal or earlier versions, stale profiles and missing rollback.
- E7-04 · Inject a SQLite abort, run the old agent, recover the previous definition after restart and restore without recovering old grants. Block library deletion while current or previous references exist. Verify independent removal retains results.
- E7-05 · Upgrade the E6 schema with a custom prompt, check the backup and verify an empty saved library. Inspect WPF captures in light, compact dark and high contrast.

```powershell
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter "FullyQualifiedName~Catalog|FullyQualifiedName~Package"
```

Use the [E5 prerequisites](#e5-local-discovery) for the full optional integration suite. The file update test passes the path at the picker boundary. The WPF journey uses a temporary data root and invokes the high-contrast resource path without changing system preferences.

## E8 guided workflows

Run [WorkflowTests](../tests/NervOS.IntegrationTests/WorkflowTests.cs) and the complete Release suite. Use isolated storage and fake providers.

- E8-01. Check one-time local approval, denial, revocation, replay, replacement after preview and refusal for configured or organizer agents.
- E8-02. Reject invalid UTF-8, oversized, hidden-format and malformed changes. Verify added and removed line counts for multiple sections and a new file.
- E8-03. Freeze two to five plain instructions. Reject missing, hidden and oversized inputs. Attempt stale consent and malicious instructions in data. Check submission count, generic history labels and cancellation.
- E8-04. Exercise WPF tool preview, explicit draft copy, add, remove, invalid and valid plans, per-step approval, saved report, narrow dark and high-contrast rendering. Check the E8 captures under the integration test output directory.
- E8-05. Suspend a waiting run and check cleared instructions, refusal of old consent and zero submissions. Repeat existing tool, guided run, local-only, queue, storage and SDK tests. Manually qualify file selection, keyboard, assistive technology, display scaling and first-use comprehension separately.

## E9 remote agents

Run [RemoteAgentTests](../tests/NervOS.IntegrationTests/RemoteAgentTests.cs) with the existing local companion, discovery and SDK tests. Never contact the placeholder public IP. The test transport maps only the asserted test destination to a loopback TLS fixture. Other cases use in-memory peers.

- E9-01. Reject missing network approval, special-use addresses, alternate endpoints and mixed local or remote address formats. Local-only must produce zero opens.
- E9-02. Reject a wrong certificate before pairing, an expired challenge, a local code, a fingerprint used as a secret and incorrect credentials.
- E9-03. Check expiry independently of review age, endpoint changes, new session IDs, stale reviews, absent consent and history isolation.
- E9-04. Revoke before dispatch, revoke during execution, suspend and enable local-only. Ignore late results, retain uncertain status and prevent retry or fallback.
- E9-05. Check optional cancellation confirmation, incorrect identity, lost acknowledgement and mismatched response session.
- E9-06. Exercise real WPF, isolated SQLite and synthetic TLS. Verify network consent reset on edit, masked input clearing, remote profile, progress, saved result and disconnection. Inspect E9 captures at normal and narrow widths, dark and high-contrast states. Repeat the full Release and SDK suites. Live interoperability, independent operator review, first-time usability and physical assistive technology require separate evidence.

## E10 plugins

Use isolated roots and synthetic OAuth and Gmail responses. See GmailTests and PluginTests.

- E10-01. Reject web registration, wrong state, denial and excess scopes. Validate PKCE with a real ephemeral loopback callback. Avoid live accounts.
- E10-02. Check encrypted persistence, client binding, refreshed mailbox mismatch, redirects, query encoding, maximum excerpts and local disconnect.
- E10-03. Require explicit consent and a valid owner. Interrupt delayed sign-in and searches with privacy changes, suspend, external denial and disconnect. Reject late results.
- E10-04. Exercise the WPF directory, filters, agent and query changes, preview, existing draft protection and exactly one approved fake model invocation. Inspect light, compact dark and contrast screenshots.
- E10-05. Repeat keyboard navigation, accessibility, Release, format, full regressions and SDK checks. Live Google sign-in, third-party verification, physical assistive technology and release qualification are separate checks.
