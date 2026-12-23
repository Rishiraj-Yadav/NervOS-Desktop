# Delivery order

Phase 0 verified the toolchain. Phase 1 fixed [MVP scope](../MVP-PLAN.md). Phase 2 defines design and contributor guidance. [Phase 3](development.md) is scaffolding only. Phase 4 delivers M1–M5 in order. Phase 5 rechecks the integrated product and Phase 6 packages it. M6 spans those last two phases. The user requested Phase 7 for [MVP interface refinements](ux.md) after packaging. It covers onboarding, assistant output choices, storage navigation and About in the source build. Phase 8 repackages that interface as an internal candidate and repeats T21–T22 on disposable Windows profiles. Each installer retains its own qualification.

| Brief | User-visible proof | Checks |
|---|---|---|
| [M1 Desktop foundation](milestones/M1.md) | Install the shell, change theme, close and reopen with preferences intact. | T01 T02 T03 T04 |
| [M2 First cloud text task](milestones/M2.md) | Connect OpenAI or Gemini, review a pasted paragraph in Writing Assistant and reopen the completed rewrite offline. | T05 T06 T07 T08 |
| [M3 Profiles and local models](milestones/M3.md) | Create a Project Reviewer, duplicate it, change instructions, select an installed local model and run offline. | T09 T10 T11 |
| [M4 Document processing and export](milestones/M4.md) | Drop a lecture PDF, review the actual text, generate study notes and export them. Repeat with a TXT document. | T12 T13 T14 T15 |
| [M5 Queue and Windows lifecycle](milestones/M5.md) | Start work, enqueue another task, close to tray, cancel one and open the other result from a notification. | T16 T17 T18 T19 T20 |
| [M6 Windows release candidate](milestones/M6.md) | Install on clean Windows, finish both demo journeys, upgrade preserving history and verify removal choices. | T21 T22 T23 T24 |
| [Phase 12 engine foundation](decisions/0008-engine.md) | Existing WPF journeys run through one application interface. Preserve single-use review, permission checks and one sequential worker. | T01 T05–T20 T23 T24 |
| [Phase 13 tools and approval](decisions/0009-tools.md) | Set per-agent access, review one local input in Activity, approve once or deny and inspect the outcome. | T03 T06 T09 T12–T14 T19 T20 T23 T24 |
| [Phase 14 File Organizer](decisions/0010-organizer.md) | Preview selected files, approve local moves in Activity and review undo. | T03 T06 T09 T12 T15 T19 T20 T23 T24 |
| [Phase 15 Multi-Step Agent Execution](decisions/0011-guided-steps.md) | Preview three tasks, approve each separately, stop or resume in-session and reopen related results. | T03 T05–T08 T10–T14 T16–T20 T23 T24 |
| [Phase 16 MCP gateway and external tools](decisions/0012-mcp.md) | Connect a trusted local server, choose a tool, check inputs, approve once and inspect the response. | T03 T06 T08 T09 T11 T19 T20 T23 T24 |

Check [status](status.md) before work. Record evidence against the [matrix](testing.md). The ten-minute first-result target is a usability measurement. P1 enhancements and all P2 features stay outside release gates. A failed dependency blocks its acceptance claim, not independent verification.

## AI Agent Task Manager and System Monitor

User-requested addition after Phase 16. Keep the single worker, explicit reviews and five navigation destinations. Add live native-agent profiles, a reviewed chat view, machine counters, estimated spending, queue holds and limits. [Decision 0013](decisions/0013-monitor.md) defines the measurement boundary. See TM-01 through TM-06 in [testing](testing.md) and [status](status.md) for evidence. Connected agent hosting and unattended scheduling remain outside this slice.

## Ecosystem work

The [ecosystem assessment and implementation plan](ecosystem-plan.md) compares Create, Install and Connect with the current source. E1 implements shared identity and consistent status for native agents in source. E2 adds [guided creation and instance limits](decisions/0015-create.md) with [E2-01–05](testing.md#e2-guided-setup). E3 adds [one local text companion](decisions/0016-local-app.md) to the source build. E4 adds the [Python SDK](../sdk/python/README.md) and [optional cancellation](decisions/0017-python-sdk.md). E5 adds [local discovery and adapters](local-discovery.md) under [decision 0018](decisions/0018-local-discovery.md). E6 adds [local .nervos packages](packages.md) under [decision 0019](decisions/0019-agent-packages.md). E7 adds the [offline catalog, updates and rollback](catalog.md) under [decision 0020](decisions/0020-template-catalog.md). E8 adds [custom guided workflows and local change review](workflows.md) under [decision 0021](decisions/0021-workflows.md). E9 adds [temporary remote text agents](remote-agents.md) under [decision 0022](decisions/0022-remote-agents.md). Installer scope is unchanged.

## E10 plugins

[E10](decisions/0023-plugins.md) introduces a searchable Plugins page and native Gmail read-only access for reviewed native agent tasks. See [setup](plugins.md) and [E10 checks](testing.md#e10-plugins).
