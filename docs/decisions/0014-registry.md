# 0014 · Unified native agent registry

Accepted for the user-requested E1 redesign. Supersedes no prior decision.

## Context

A display label can change or be reused. Different lookups for cards, history and Task Manager could split an agent's history or mistake an old failure for a current outage.

## Decision

Use a read-only Application projection of the native definitions, custom profiles and File Organizer. Core owns stable identities and capability rules. Resolve actions against current engine state. Keep model availability, queue eligibility and previous outcomes independent. Preserve the original task label for historical display.

## Alternatives and consequences

Joining on names makes renames unsafe. A second writable inventory would need synchronization with profiles and permissions. Deriving the inventory keeps one owner for each setting but requires a one-time SQLite upgrade for historical built-ins. Unrecognized history stays separate. File Organizer retains its own approval and undo path.

Verify with the [registry checks](../testing.md#e1-registry) and [upgrade rules](../database.md#e1-stable-keys).
