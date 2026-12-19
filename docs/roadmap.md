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

Check [status](status.md) before work. Record evidence against the [matrix](testing.md). The ten-minute first-result target is a usability measurement. P1 enhancements and all P2 features stay outside release gates. A failed dependency blocks its acceptance claim, not independent verification.
