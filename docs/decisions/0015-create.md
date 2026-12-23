# 0015 · Guided agent setup and instance limits

Accepted for user-requested E2. Extends decisions 0009, 0013 and 0014. Supersedes none.

## Context

Users want a short path from an idea to a reviewed first task. They may need stricter controls for one agent while keeping shared protection for the whole PC user profile.

## Decision

Reuse the custom profile editor. Starter buttons fill editable text from existing built-ins. Store a fixed icon choice, blocked tool categories and optional caps with the versioned profile. A tool made available here still goes through the existing permission and approval flow. Saved options never confer session grants. Copies receive a new identity and independent usage.

At dispatch, check shared limits against all usage. Apply both the reviewed and latest profile limits against usage for the same stable ID. Use the shortest enabled deadline. A profile edit can restrict an already queued task. Relaxing a limit takes full effect on new reviews. Keep a single worker and the existing model and input authorization checks.

## Alternatives and consequences

A UI-only quota would miss waiting tasks and chat. Counting visible history would reset spending after deletion. Reusing UsageDays preserves charges and avoids extra counters. The additive schema migration requires a compatible build. Cost and timeout limitations from decision 0013 still apply. No new network path, dependency, credential store or scheduling.

See [E2 checks](../testing.md#e2-guided-setup).
