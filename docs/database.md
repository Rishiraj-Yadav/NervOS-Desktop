# Data and migration plan

M1 uses EF Core SQLite in Infrastructure. The initial migration creates Preferences with one integer key (1) and a text Theme (Light or Dark). M2 adds CloudWriting with one connection, tasks, events and results. M3 adds ProfilesAndLocalOnly. LocalOnly defaults to false. Agents stores versioned text profiles including instructions, destination and local model digest.

M4 adds DocumentResults. Agents.AllowDocuments defaults to false for existing custom profiles. Results.SourceName is a nullable basename saved with output in the completion transaction. Result deletion removes both. Document bytes, extracted text, source paths and file identities stay out of SQLite.

M5 adds QueueLifecycle. Tasks.QueueOrder defaults to zero for historical rows. Serialized admissions assign the next order above existing rows. Stage and QueueOrder are indexed together. Cancelling is appended to the persisted stage values. Startup records Interrupted once for each queued, running or cancelling row. No task content is reconstructed. Preferences adds QuitOnClose, MuteNotifications and TrayExplained, all initially false. Sign-in state comes from the current user's NervOS shortcut.

Phase 15 adds GuidedSteps. Tasks.RunId is a shared opaque GUID, StepNumber is one-based and StepName is a fixed label from Core. All three are nullable for ordinary tasks and existing history. The task insert records them together. Intermediate outputs are saved using the normal Results policy. Pending inputs, plan state and consent are never persisted. Related results are matched by run ID. Removing a result does not remove its siblings. Earlier builds reject this schema. Preserve the backup when testing an upgrade.

Each connection revision is a new GUID. If Remember is selected, the revision names a user-protected blob in Credentials. The database contains the provider, model, revision and remember flag. A restart requires reconnection for session credentials and fresh discovery for local models. Task metadata records a unique review ID, connection revision, assistant label, optional profile ID, version, model, provider, outcome and UTC update time. Removing a profile leaves these snapshots intact. Each event has a per-task sequence and an Attempt number starting at 1; the attempt column is non-null and existing events migrate as attempt 1. Event sequence numbers increase from the latest event for that task. A result uses its task ID as the primary key. Startup interrupts unfinished tasks without provider access.

Startup checks that the applied migrations match a prefix of the known sequence. Under exclusive ownership, a pending migration on an existing database first creates a SQLite backup in Backups/pre-upgrade.db. A stale EF migration lock can then be cleared. A newer schema or failed migration blocks startup with recovery guidance. No automatic reset or restore occurs.

~~~text
%LOCALAPPDATA%/NervOS/
  Data/nervos.db             SQLite and associated journal files
  Credentials/               user-protected blobs if Remember is chosen
  Logs/                      bounded diagnostics
  Backups/                   migration recovery copies
~~~

Keep binaries separate. Tests supply a temporary root before storage, logging, startup or credential initialization.

| Record | Fields and rules |
|---|---|
| Preferences | Theme, onboarding, tray, sign-in startup, notifications and local-only mode. Persist successful setting changes. |
| Connections | Stable ID, provider, selected model, revision and optional credential reference. No raw key. |
| Agents | ID, name, description, instructions, enabled flag, allowed inputs, connection selection, version and timestamps. Duplicates are independent. |
| Tasks | ID, unique review ID, order key, optional live agent reference, historical name/version, provider kind, model, revision, state, safe outcome code and UTC times. No source text or request body. |
| TaskEvents | Task ID and sequence uniquely order event type, one-based attempt number, UTC time and safe reason code. No arbitrary payload or fixed event-count limit. |
| Results | ID, unique task ID, output text, optional source basename and completion time. No original document, full path or raw prompt. |

Index state plus order key for dispatch, agent plus time for history and result time for recent outputs. Store UTC and render local time.

## Lifetime

Historical task labels survive agent and connection deletion. Saved agent instructions are configuration. Per-task input, preview text and extracted contents stay in memory. Outputs and filenames may contain private data.

Each transition and event commit together. Completion includes the result row. Never hold a transaction during network calls. Use short-lived contexts and serialize conflicting writes.

Deleting a result removes output and basename while leaving a task with “Result deleted”. Deleting a terminal history entry removes its events and any remaining result after confirmation. Exports remain untouched. This is logical deletion. SQLite pages and backups may retain data.

When Remember is off, keep the key in memory. On replacement, protect the new credential before switching references, then retire the old blob. On failure require reconnection.

## Migration rehearsal

Use versioned migrations from the initial schema. Keep previous schema versions as synthetic upgrade fixtures. Acquire exclusive application ownership, make a consistent SQLite backup before upgrading existing data and check representative records after migration. Do not copy a live database without accounting for journaled changes.

Refuse unknown newer schemas. On failure stop writes and retain recovery material. Restore only a verified compatible backup while the app is stopped and after confirmation. Never silently reset a database. Keep the last pre-upgrade backup until replaced or removed. Include backups in uninstall disclosures.

## Agent usage migration

Migration 20261220150819_AgentUsage adds nullable Preferences.LimitsJson and UsageDays keyed by local dispatch day and stable agent ID or built-in name. No backfill. Null settings use the previous four-slot queue and no time, call or budget limit. Invalid settings fail closed. Calls, reported token sums, missing-count totals, decimal USD estimates and unknown-cost counts contain no request content. Running and terminal transitions update the counters inside the same SQLite SaveChanges as the corresponding task event. An interrupted dispatch retains unknown usage. Removing a task, result or profile preserves aggregates. The next model dispatch in a later month removes prior months. Backup copies can retain them longer. A pre-upgrade backup is created by the existing migration path.

## E1 stable keys

Migration 20261222053517_StableAgentKeys adds nullable Tasks.BuiltInKey. Only rows with no AgentId and an exact historical label receive a key. Writing Assistant maps to `builtin:writing`, Study Buddy to `builtin:study` and Document Assistant to `builtin:document`. The same exact labels in UsageDays.Agent become those keys. No amounts or counters are recomputed. Custom GUIDs, task labels, versions and outputs remain intact. The organizer has no model history.

Unknown legacy tasks stay individually addressable by task ID. A duplicate usage key aborts the transaction. If upgrade fails, close NervOS and retain the database and pre-upgrade.db together for recovery. Never merge conflicting usage rows by name. Older builds refuse newer schemas. Restoring an older snapshot loses subsequent work.

## E2 profile settings

Migration 20261222055241_AgentOptions adds six columns to Agents. Icon and Blocked use integer values. DailyCalls and Seconds are integers. DailyUsd and MonthlyUsd are decimals stored as text. Zero means the default person icon, no extra tool restrictions or no additional cap, respectively. Existing document settings, IDs, versions and usage are retained. No permissions, files, chat or drafts are added to storage. The existing pre-upgrade backup and newer-schema refusal apply.

## E3 connected attempts

Migration 20261222060442_ConnectedAttempts adds nullable Tasks.ExternalId. Existing rows remain native. Connected rows use Provider.Connected, the public certificate fingerprint in Digest, pairing session ID in Revision, a unique local task ID, review ID and a distinct external correlation ID. Group by the fingerprint in the connected namespace. Names are historical display text only. Queued and running events are committed before sending. Completion stores plain text atomically with the terminal event. Interruption becomes Outcome unknown, including startup recovery. Never replay. No input, address, pairing code or key is stored. Connected work adds no model usage row. The prior backup and newer-schema refusal apply.

## E6 agent packages

Migration `20261222065114_AgentPackages` adds nullable TEXT `Agents.PackageJson`. Existing profiles have null provenance. Installed instances store a normalized snapshot of all nine manifest fields alongside their own editable settings. No source path, file reference, session grants or connection secrets are added. Each installation receives a new GUID. The ordinary profile version tracks edits independently of the package version. Removing a profile removes its embedded definition. Tasks, results and historical usage remain subject to the existing retention rules. The pre-upgrade backup and newer-schema refusal apply.

## E7 template catalog

Migration `20261222144605_TemplateLibrary` adds nullable Agents.PreviousJson and a Templates table with a local GUID and normalized v1 Manifest. Existing PackageJson values and instance IDs remain intact. The upgrade creates no saved entries. PreviousJson contains the previous manifest, effective purpose and instructions, with no grants, provider keys, selected paths or history fields. Ordinary edits keep it. The next upgrade replaces it, rollback clears it and removal deletes it with the profile. Explicitly saved definitions persist separately. Application refuses removal while the exact definition is referenced by an installed profile or rollback snapshot. The standard pre-upgrade backup and newer-schema refusal apply.

## E8 guided workflows

No schema change. Custom runs reuse GuidedSteps with fixed numbered labels. Instructions, file previews, consent and unsent inputs are session data. Ordinary result content and source names can contain private details. Closing a run leaves its saved results intact.

## E9 remote agents

Reuse ConnectedAttempts. For a remote peer, Tasks.Digest contains `remote:` followed by the SHA-256 digest of the canonical remote pairing address including the normalized uppercase pin. Local fingerprints remain unchanged. The display name carries a remote prefix. No endpoint field, secret, review text, expiry or grant is stored. Names and successful output supplied by the operator may themselves contain sensitive information. Ordinary result deletion is local. No new schema or credential record.

## E10 plugins

No schema change. Credentials/gmail.bin holds the Windows current-user protected account and refresh token bound to the desktop client ID. Optional Credentials/gmail.bin.app stores the separately protected imported desktop registration. Disconnect removes gmail.bin and retains the app registration. Queries and previews stay in memory. Standard model results may contain email text.
