---
name: nervos-review
description: Use for an explicit architecture, reliability or security review of NervOS Desktop. Avoid for routine UI edits.
---

# NervOS Review

Read docs/architecture.md, docs/security.md and relevant decisions. Follow the actual data from a user action to persisted state and provider dispatch. Inspect process and reference boundaries, permission revocation, shutdown, replay, logs and exports where touched.

For each concern, name a reproducible trigger, affected file and line, consequence and smallest regression check. Separate confirmed defects from unresolved assumptions. Report highest-impact items first. If none, state residual risks. Leave files unchanged for a review-only request.
