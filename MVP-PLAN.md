# NervOS Desktop v0.1.0 | Phase 1 product plan

**Approved MVP scope.** This document describes intended behavior for the new Windows product. See [verified status](docs/status.md) for delivered features and checks.

## 1. Product promise

A Windows user can configure reusable AI assistants, give them tasks, see what is running, control which documents leave the PC and retrieve results later. Start with students and developers working with notes, PDFs and project documents.

The release demonstration is a user turning one lecture PDF into notes and a quiz, closing the window while work runs, and reopening saved results without another model call. A second demonstration uses a custom assistant on pasted text.

**Target** — A first-time user with a working model connection should reach a useful result within ten minutes of opening the app. Measure setup time and model latency separately. This is a target to test.

## 2. Product boundaries

- Windows 11 x64, one Windows user profile, local desktop only. No separate NervOS login, hosted backend, browser dashboard or administrator service.
- C#, .NET 10, WPF/XAML and MVVM. One application process with a background task queue, a single-instance guard and a tray icon. The interface stays responsive. A separate engine can be considered if work must survive full application exit.
- SQLite stores agent definitions, task state, local results and settings. Use versioned migrations. Protect saved credentials through Windows user-scoped protection. Keep credentials out of task records, prompts, diagnostics and exports.
- One active cloud connection (OpenAI API or Google Gemini, approved for M2) and one existing local Ollama installation in M3. Users supply their own access or running model. Check the selected model’s availability before first use. Never silently switch providers.
- The three built-ins use the same configurable execution path as custom agents. Each task has one bounded model request. No arbitrary scripts, autonomous loops or executable downloads.
- Local work continues while minimized or in the tray. Windows sleep can interrupt tasks. Full exit, shutdown or sign-out stops local processing. No unattended scheduling in this release.

## 3. What users can do

| Surface | Main actions | Required feedback |
|---|---|---|
| First launch | Choose local, cloud or explore sample | Explain prerequisites, data destination and possible charges |
| Home | Start task, resume viewing active work, reopen recent outputs | Show pending decisions, running and queued counts, last failure and next action |
| My Agents | Use, duplicate, create, edit, disable or remove a profile | Show purpose, model, allowed inputs and last task |
| New Task | Pick agent, type or paste text, optionally drop one file, preview, run | Show exact input, destination, current queue position and permission |
| Activity | Filter by agent or status, inspect, cancel, run again | Timestamped events, elapsed time, outcome, recovery guidance |
| Results | Open, copy, export Markdown or text, delete | Output, source filename, agent, provider, model and completion time |
| Settings | Test, replace or remove connections, configure privacy, startup, tray and notifications | Show effective behavior, missing dependencies and storage controls |
| Tray | Reopen, view active count, cancel all managed work or quit | Distinguish closing the window from ending processing |

Use five sidebar entries — Home, My Agents, Activity, Results and Settings. New Task opens from Home or an agent. Keep permissions in the task review and agent settings. Support keyboard navigation, visible focus, scaling, light/dark themes and status labels that work without color.

## 4. First launch to first result

1. Run NervOS-Setup.exe on a clean PC. Choose shortcuts and optional start at sign-in, off by default. Launch from Start. The installer includes the application runtime. No developer tools required.
2. Choose **Try a sample** to explore a clearly labeled prerecorded result without an account or network, or choose **Connect a model**. Sample mode never presents a simulated task as real.
3. For cloud, enter a provider API key, choose whether to save it and test with disclosure of any billable request. For local, check the local endpoint and list available models. If none are available, show setup guidance and Retest. No automatic downloads.
4. Choose Study Buddy, Document Assistant or Writing Assistant. Show an example, a default task and a button to customize.
5. Drop one text-based PDF or TXT file, or paste text. Extract locally. Show the extracted text, filename, size and destination. Permit editing or removing the input. Never read adjacent files.
6. Reject unreadable, locked, image-only or oversized input before any model request. Initial limits proposed for testing are 10 MB per file, 50 PDF pages and 20,000 input characters, subject to the selected model's smaller context limit. No silent truncation. Suggest an excerpt or smaller text file.
7. Select an output, for example notes with ten review questions. Review the payload and model. Require explicit consent for each cloud submission. Local-only mode blocks cloud requests. Changing content, destination or model invalidates consent.
8. Select Run. Persist a task ID and the reviewed configuration. Queue additional tasks in order. Run one at a time. Each task uses the reviewed input even if its source file changes. Recheck authorization before dispatch.
9. Show actual stages such as queued, requesting model and saving result. Never fabricate percentages. Closing the window sends the app to the tray with a first-use explanation.
10. On success, save the result before notifying. Clicking the notification or Activity row opens the same result. Copy or export through a Save As dialog. Confirm replacement of existing files. Never overwrite the source.
11. Reopen Results after restarting Windows. Viewing saved output requires no model connection. Deleting history explains exactly which local result will be removed and leaves manually exported files alone.

## 5. Reusable assistants and user control

- **Study Buddy** produces key concepts, revision notes, questions and a separate answer key.
- **Document Assistant** produces a summary, decisions, action items and unanswered questions. Flag missing details instead of fabricating them.
- **Writing Assistant** rewrites selected text for tone or clarity. Show original and draft side by side during the task. The user chooses what to copy.
- **Custom agent** — Choose New Agent, start blank or duplicate a template, name it, enter instructions, select model and accepted inputs, then save. Example: "Project Reviewer" turns pasted project notes into risks and next steps. Test using the normal review flow. Editing affects future tasks. Removing a profile preserves previous results.
- Each task is independent. No automatic cross-task memory. Source content is untrusted data. Model output is displayed as inert text. It cannot launch apps, change permissions, call tools or execute commands.
- Keep raw input in memory for the current session by default. Persist task metadata and output locally, not raw documents. Clear temporary input on completion or cancellation. Run Again opens a fresh review and asks for missing input. Results may contain sensitive text. Explain this in onboarding and provide delete controls.

## 6. Reliability contract

Task lifecycle — Draft → Review → Queued → Running → Completed, Failed, Cancelled or Interrupted. A cancel request during execution shows Cancelling until resolved.

| Situation | Behavior to verify |
|---|---|
| Invalid key or local model offline | Offer connection settings and retest. Preserve draft. No cloud fallback. |
| Double-click Run | Create one task and issue at most one request for that submission. |
| Queued task cancelled | Remove it before dispatch. Never contact the provider. |
| Running task cancelled | Request cancellation, reject late results and explain possible provider processing or billing. |
| Timeout or crash after submission | Record uncertainty. Never replay automatically. Require a new reviewed submission. |
| Connection removed before dispatch | Stop the affected queued work and explain how to reconnect. |
| Quit with active work | Show active count. Offer Stay in tray or Cancel and quit. |
| Restart after unexpected exit | Mark unfinished tasks interrupted, including queued tasks whose input was in memory. Keep completed results. |
| Save fails | Do not report success. Offer copy or alternate export while output is available. |
| Notifications disabled | Keep every result available in Activity and Results. |

## 7. Build sequence and release gates

| Milestone | Deliverable | Proof before advancing |
|---|---|---|
| M1 | Installable shell, navigation and local storage | Install, open, persist preferences, reopen and uninstall on clean Windows |
| M2 | First real text task | One template with one provider returns a result, saves it and reopens offline |
| M3 | Agent editor and second provider | Custom profiles persist. Local-only works without cloud credentials and never falls back |
| M4 | File review and three templates | PDF/TXT extraction, rejection cases, permission and export tests pass |
| M5 | Queue, tray and recovery | Queue two tasks, close window, cancel one, reopen result, simulate crash and verify no replay |
| M6 | Release candidate | Clean install, upgrade preserving data, uninstall with explicit data choice, accessibility and privacy checks |

Use deterministic fake providers and synthetic documents in automated tests. Test real providers separately with explicit authorization and sample input. Record Windows version, build, command, result and skipped cases. Test the packaged EXE on a clean Windows 11 x64 account without Visual Studio or the SDK. Check installer publisher/signing status before public distribution. A developer build alone cannot qualify the installer.

**Out of scope** — external agent discovery/control, arbitrary package execution, marketplace, SDKs, MCP, account connectors beyond model providers, multi-agent workflows, scheduled automation, automatic memory, system-wide shortcuts, Explorer extensions, OCR and remote management. Revisit after the core demonstration passes.

## 8. Project handoff

Read [status](docs/status.md), [architecture](docs/architecture.md) and [roadmap](docs/roadmap.md). [Contributor instructions](AGENTS.md) and [Codex setup](docs/codex.md) replace the Phase 1 draft instructions.
