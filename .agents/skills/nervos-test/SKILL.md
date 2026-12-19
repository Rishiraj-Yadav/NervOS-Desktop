---
name: nervos-test
description: Use when asked to test a NervOS Desktop change, reproduce a regression or assess coverage. Release qualification uses nervos-release.
---

# NervOS Test

Map the change to docs/testing.md and its milestone gate. Check the actual repository for supported commands. Never treat planned commands as evidence.

Use synthetic input, a dedicated temporary data root, stub providers and a controllable clock or dispatch barrier for races. Prevent access to real profiles and external models. Reproduce the failure, confirm expected behavior and check adjacent paths. Include exact commands, outcomes, skips and unmet environment needs. Separate smoke results from full acceptance.
