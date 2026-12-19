---
name: nervos-release
description: Use for a NervOS Desktop installer readiness review or release candidate gate. Does not authorize signing, publishing or distribution.
---

# NervOS Release

Read docs/release.md and docs/testing.md. Identify the exact artifact and revision. Compare acceptance IDs to evidence for that build. Check the clean machine, offline opening, upgrade, data retention, removal and signature cases.

Only perform destructive installer tests on an authorized disposable test machine. Missing evidence stays pending. Return a gate table with pass, fail or unverified, plus blockers. Never publish or mark a version released as part of an assessment.
