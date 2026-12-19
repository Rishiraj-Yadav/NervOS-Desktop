# NervOS Desktop | RC2 audit and next release

## Recommendation

Keep 0.1.0-rc.2 in private testing. Finish the offline model journey and validate a fresh candidate before expanding the scope. The strongest demonstration is turning a real text-based lecture PDF into ten questions and an answer key, then finding and exporting it offline. The [approved scope](../MVP-PLAN.md) is for managed assistants. An agent here is a reusable profile for a reviewed model request. There is no external process discovery or autonomous tool loop.

## What was verified

The submitted ZIP identifies revision 20e8ca0f0d93041a4f5c7c01fa1d2f5cc6c570f1. Its SHA-256 is 0A693BD3B6F5D79E66B7C65E768528E9C4F19B8212EF16D5CFDFEEEE0CF382B7. The local checkout matched that revision before changes. The archive includes source and installer recipes. The installer itself was found separately in the checkout. Its digest matches the [recorded RC2 artifact](status.md) and the Windows signature check reports NotSigned.

| Evidence | Outcome |
|---|---|
| Extracted source | Release build, zero warnings or errors. Four unit and 98 integration cases passed. Formatting passed. |
| New regressions against baseline | Both reproduced before fixing. One lost edited text and the other left the previously selected result visible after a storage read failure. |
| Updated source | Release build, zero warnings or errors. Four unit and 100 integration cases passed without skips. Formatting and whitespace checks passed. |
| Prior qualification only | Live Gemini rewrite and clean Windows installation, RC1 upgrade, recovery, retention and explicit removal. These were not repeated in this audit. |
| Still unverified | Real offline Ollama, real OpenAI generation, first-time human timing, physical accessibility checks, and a packaged build of the changes below. |

Automated tests use controlled providers, isolated databases and Windows UI exercises. No production credentials or real document inputs were needed. A passing test count is separate from the [24 acceptance checks](testing.md).

## Plan comparison

| Area | Implemented | Important limitation |
|---|---|---|
| M1 | WPF shell, Home, My Agents, Activity, Results, Settings, theme, sample and preferences | Setup runs through Home and Settings. Observe new users completing it unaided. |
| M2 | Pasted text, reviewed single generation, SQLite result and reopen offline, copy and deletion | One active cloud connection. OpenAI and Gemini use a fixed catalog. Provider availability needs independent confirmation. |
| M3 | Create, edit, duplicate, disable and delete profiles. Local-only policy and Ollama adapter | Live T10 is open. The adapter requires explicit evidence of local execution. |
| M4 | Writing Assistant, Study Buddy, Document Assistant, concise options, PDF and UTF-8 TXT import, TXT and Markdown export | One supported file, 10 MB, 50 PDF pages, 20,000 UTF-16 code units. No OCR. Reading order and generated answers need user review. |
| M5 | Four admitted tasks, one active worker, timeline, cancellation, interruption recovery, tray and opt-in startup | Full exit ends local processing. [Result banners](decisions/0007-lifecycle.md) last 12 seconds and newer ones replace older ones. No Windows notification history. |
| M6 and later refinements | Self-contained Windows installer, optional shortcuts, migration safeguards, startup cleanup, onboarding choices, About and storage links | RC2 is unsigned. Previous installer evidence only applies to those bytes. |

## Two fixes in the checkout

1. [Document import](../src/NervOS.Desktop/Shell/DocumentViewModel.cs) now requires explicit replacement of a draft from the picker or a file drop. Declining keeps text and source metadata, and clears approval. [Test](../tests/NervOS.IntegrationTests/DocumentTests.cs) covers rejection and accepting a subsequent replacement.
2. [Result opening](../src/NervOS.Desktop/Shell/WritingViewModel.cs) clears the old selection and text before a new read. [Test](../tests/NervOS.IntegrationTests/QueueTests.cs) injects a storage failure, checks that the old output cannot be copied and verifies a later successful read.

The original ZIP and packaged RC2 remain unchanged. Retest the actual replacement dialogs with synthetic files and the new installer on disposable Windows. No version bump or schema change was made.

## Next work in priority order

1. **Close live T10.** No runtime was found on PATH or in the default per-user location during review. Use an authorized disposable system with a compatible runtime, preinstalled local GGUF model and no cloud key. Record versions. Follow [local requirements](providers.md#local-ollama), disconnect external networking, enable local-only and restart the runtime. Check discovery, approve one synthetic task, verify the result after reopening offline, and repeat with an empty list and stopped service. Verify zero cloud calls and actionable messages. Keep privacy checks intact if metadata is incompatible.
2. **Prove user value.** Give five first-time users a synthetic lecture and a writing task. Observe setup without coaching. Record connection time, model delay, ability to identify what leaves the PC, first useful result, answer quality, export and offline reopen. Compare to the ten-minute target. Include keyboard and screen reader use, a monitor scale change, actual sign-in and picker/drop checks. Do not record participants' private inputs.
3. **Improve history and trust feedback.** [History](../src/NervOS.Infrastructure/Persistence/WritingStore.cs) loads all metadata on every [queue refresh](../src/NervOS.Desktop/Shell/WritingViewModel.cs). Benchmark 1,000 and 10,000 synthetic tasks, then page or virtualize if needed. Filter by stable agent identity to distinguish reused names. Heading and confirmation text should identify any saved result, not just rewrites. Prefer a visible local/cloud indicator near Run. Separate storage failures from provider errors.
4. **Prepare a new internal candidate.** Add Windows CI for restore, build, format and isolated tests, separating interactive UI checks where required. Review dependencies, avoid reusing RC2 identity and update app, installer and build-script version checks together. Record the revision, artifact digest and signatures. Repeat [release qualification](release.md), including upgrade from RC2, and verify signing before public distribution.
5. **After acceptance, prioritize one memorable workflow.** Start with a quick file action that asks which assistant to use, previews the destination and reuses the existing reviewed queue. Add a searchable result library and optional study quiz cards. Assess demand for external agent connections before building a marketplace or scheduler. These are proposals, outside the current implementation.
