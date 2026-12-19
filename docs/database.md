# Data and migration plan

M1 uses EF Core SQLite in Infrastructure. The initial migration creates Preferences with one integer key (1) and a text Theme (Light or Dark). M2 adds CloudWriting with one connection, tasks, events and results. M3 adds ProfilesAndLocalOnly. LocalOnly defaults to false. Agents stores versioned text profiles including instructions, destination and local model digest.

M4 adds DocumentResults. Agents.AllowDocuments defaults to false for existing custom profiles. Results.SourceName is a nullable basename saved with output in the completion transaction. Result deletion removes both. Document bytes, extracted text, source paths and file identities stay out of SQLite.

M5 adds QueueLifecycle. Tasks.QueueOrder defaults to zero for historical rows. Serialized admissions assign the next order above existing rows. Stage and QueueOrder are indexed together. Cancelling is appended to the persisted stage values. Startup records Interrupted once for each queued, running or cancelling row. No task content is reconstructed. Preferences adds QuitOnClose, MuteNotifications and TrayExplained, all initially false. Sign-in state comes from the current user's NervOS shortcut.

Each connection revision is a new GUID. If Remember is selected, the revision names a user-protected blob in Credentials. The database contains the provider, model, revision and remember flag. A restart requires reconnection for session credentials and fresh discovery for local models. Task metadata records a unique review ID, connection revision, assistant label, optional profile ID, version, model, provider, outcome and UTC update time. Removing a profile leaves these snapshots intact. Each event has a per-task sequence. A result uses its task ID as the primary key. Startup interrupts unfinished tasks without provider access.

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
| TaskEvents | Task ID and sequence uniquely order event type, UTC time and safe reason code. No arbitrary payload. |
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
