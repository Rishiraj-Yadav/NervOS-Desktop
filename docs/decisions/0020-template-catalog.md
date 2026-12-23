# 0020 · Offline catalog and per-instance version changes

Accepted for E7 at the user's request. Extends [0019](0019-agent-packages.md) with explicit retention, updates and rollback. No decisions superseded.

## Context

A template may have several installed copies with different models, text, permissions and tasks. Changing every copy when a package changes could alter reviewed work, expose data or remove user edits. Downloaded packages can impersonate a publisher or ask for extra access.

## Decision

Embed six data-only v1 resources in the application assembly and read them through the existing manifest decoder. A user's separately saved templates are stored in SQLite only after **Save to library**. Search, filtering and version comparisons use local data. Catalog and file installs enter the same review flow. Bundled labels describe distribution and confer no execution privilege.

The update targets one immutable profile revision and a reviewed candidate with the same ID and publisher label and a strictly larger numeric version. Check for conflicting definitions across the catalog, installed copies and rollback snapshots. Recheck the profile under the engine lock before writing. Keep the agent ID and advance its profile revision. Compare requested access, start new access off, preserve custom text by default and invalidate previous grants. The original reviewed task snapshot and normal dispatch checks still apply.

Use one rollback point containing the displaced definition, effective purpose and instructions. It is written with the profile in the same concurrency-checked SQLite operation. Restore only that snapshot through another explicit review. A completed restore consumes the rollback point. Keep the current model, limits and allowed settings where applicable. Do not restore grants. Block removal of a saved definition while any current or previous version depends on it.

## Alternatives and consequences

A network catalog, automatic updates or a common mutable installation would widen the trust boundary. An unbounded revision history would retain additional private text. The single rollback point limits retention and cannot restore an arbitrary old revision. File imports remain usable without keeping a library entry. Deleting an instance removes its embedded definitions. Explicitly saved templates survive until separately removed. Backups can contain all of these fields. Invalid updates are refused before committing and failed writes leave the old version usable. See [E7 tests](../testing.md#e7-template-catalog).
