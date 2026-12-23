# 0019 · Declarative agent packages

Accepted for E6 at the user's request. Extends the native registry and guided setup. No decisions superseded.

## Context

People need to share reusable instructions without sharing accounts, approvals, activity or executable code. E6 authorizes local data-only packages. The existing ban on arbitrary package execution remains in force.

## Decision

Use one small, strict [JSON manifest](../packages.md#format-for-authors) and no archive format. Treat all text and publisher labels as unverified. Read once from an explicitly selected local file. Review that immutable snapshot before saving. Each install creates a native profile with a fresh ID. The user selects the model and optional access within the manifest's ceiling. Active profiles cannot disagree about the definition of a publisher, package ID and version. A new export receives a new ID and publisher label.

## Alternatives and consequences

Archives would add extraction, path traversal and decompression risks. A shared installation cache would need dependency and removal rules. Instead each profile keeps its own original definition separately from working settings in one SQLite row. Removing the last instance removes the active definition. Backups may retain it. There is no permanent publisher trust or version ledger. Future catalog, upgrade and rollback behavior belongs to E7.

A malicious author can still write misleading instructions. The editor discloses the model and capabilities, requires explicit review and does not execute anything. Export uses an allowlist, a private-text check and user review. No detector can guarantee the absence of sensitive prose. Failed file validation never starts installation. Failed inserts roll back. See [E6 checks](../testing.md#e6-agent-packages).
