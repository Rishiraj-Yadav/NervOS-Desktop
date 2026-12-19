# MVP verification matrix

Every row is a planned test. Use [status](status.md) for actual results. Unit tests cover policies, integration tests use real temporary SQLite, fake transports and synthetic fixtures. Windows sessions exercise UI, tray, DPAPI and installation. Use a disposable machine for installer checks. Never redirect tests to a real user database.

| ID | Area | Evidence required |
|---|---|---|
| T01 | Dependency rules and startup | Build Release, check project references, run unit and integration tests and launch the shell. Close cleanly. |
| T02 | Settings and migrations | Fresh temporary SQLite, change theme and reopen. Simulate failed migration and newer schema. Preserve existing data. |
| T03 | Shell and sample | Navigate all five entries with keyboard. Sample works offline with zero provider calls and no real history. |
| T04 | Early packaging | Install and remove an internal build on clean Windows without SDK. Open through Start and verify second launch restores the first. |
| T05 | Cloud connection | Missing and invalid keys show actionable errors. Session key disappears after restart. Remembered key is protected. Broken storage requires reconnect. |
| T06 | Consent and duplicates | Cancel review or change text after approval. Assert zero calls until approved again. Double-click the same Run and assert one task and one generation. |
| T07 | Writing and persistence | Compare original and rewrite, then reopen offline. Only generated result persists. Verify copy, confirmed result deletion and history deletion. Record a separately authorized real cloud test. |
| T08 | Failures | Fake refusal, timeout, lost response and failed save. No retry or false completion. Offer manual rescue when text exists. |
| T09 | Agent lifecycle | Create, test, edit, duplicate, disable and delete. New tasks use new settings. Existing results retain their labels. |
| T10 | Local generation | Use an installed local model with external network unavailable and no cloud key. Stop local provider, list no models and verify clear guidance. No fallback. |
| T11 | Privacy | Enable local-only before connection tests, list calls and generation. Reject non-loopback targets and redirects. Instrument the cloud adapter and assert zero calls. |
| T12 | Files | Use synthetic PDF and TXT fixtures and compare exact reviewed content with fake provider input. Changing the original file after review cannot change the payload. |
| T13 | Limits | Exercise just below, exactly at and above file, page, text and model limits. Locked, malformed, image-only and remote files fail before dispatch. |
| T14 | Templates | Verify notes and answer key, document summary with unknowns and a rewrite. Hostile input cannot cause an extra action. Do not grade live prose by exact wording. |
| T15 | Exports | Copy and save TXT and Markdown. Cancel dialog, refuse overwrite, try a source alias, simulate read-only storage. Source remains unchanged. |
| T16 | Queue ordering | Block the first fake call and submit two more. Check FIFO, queue-full behavior, one active call, filter views and queued cancellation with zero dispatch. |
| T17 | Races | Use controlled barriers at dispatch and save. Disable agent, replace or remove connection and change local-only. Test both orderings of cancel vs completion and reject late output. |
| T18 | Tray and activation | Close to tray, finish, activate notification, delete result then activate again. Verify disabled notifications, second launch and startup opt-in. |
| T19 | Recovery | Terminate a test instance with queued, running and cancelling tasks. Reopen, check Interrupted once per task and no replay. Simulate sleep and timeout. |
| T20 | Exit | Check stay in tray, cancel all, explicit quit and bounded shutdown. Surface remote uncertainty and preserve previously saved results. |
| T21 | Release install | Clean x64 Windows with standard user and no developer tools. Verify installer identity, version, launch, offline sample and runtime inclusion. |
| T22 | Upgrade and removal | Upgrade seeded prior build. Verify migration and failure recovery. Test keep-data and remove-data uninstall on separate disposable profiles. Preserve exports. |
| T23 | Accessibility and privacy | Keyboard, focus, high contrast, both themes and scaling at 100%, 150% and 200%. Check synthetic markers against logs, alerts, settings, task data and exports according to retention policy. |
| T24 | Product proof | Perform UX journeys A through E on the candidate. Record time to first useful result and provider latency separately. List failures, skips and unmet release gates. |

## Evidence format

Record milestone and test ID, revision or artifact fingerprint, timestamp, Windows build, command or steps, expected and actual result, pass/fail/skipped, redacted evidence location and follow-up. Use synthetic markers rather than customer data. Record automated counts separately from manual checks. A missing environment or unauthorized live call stays unverified. Do not substitute mock results for live integration evidence.

Boundary checks share the reviewed limits in [security](security.md). Keep variable model content outside deterministic assertions. For a defect, add a reproduction before the fix where practical, rerun it and check the adjacent failure path. See [release](release.md).

## Phase 10 UI regression procedure

Run the commands in [development](development.md) in an interactive Windows session. The focused command after the Release build is

~~~powershell
dotnet test tests/NervOS.IntegrationTests -c Release --no-build --filter 'FullyQualifiedName~RedesignTests|FullyQualifiedName~CandidateAccessibilityTests' --logger 'console;verbosity=detailed'
~~~

[RedesignTests](../tests/NervOS.IntegrationTests/RedesignTests.cs) uses a fresh temporary SQLite database and controlled responses. RenderWorkspace saves WPF client-area PNGs under the integration test output directory in Phase10. Inspect the five destinations and review at requested outer sizes 700 × 460, 1000 × 660 and 1440 × 900. It also exercises the offline welcome, detail navigation, draft retention, search keyboard handling, no matches, a full queue and exact queued filter. The large library fixture loads 10,000 synthetic records, splits reused profile names by ID, checks output exclusion and reset, and bounds the realized rows. Report timings as observations on the test machine.

[CandidateAccessibilityTests](../tests/NervOS.IntegrationTests/CandidateAccessibilityTests.cs) checks WPF layout at 96, 144 and 192 DPI, button text and contrast, field names, sidebar bounds and the system brush overrides. These are separate exercises from physical display scaling, Windows contrast theme changes and screen reader use. Keep live provider, packaging and installer qualification separate.
