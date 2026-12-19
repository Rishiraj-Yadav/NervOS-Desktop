# NervOS Desktop | Verified state

**Phase 10 source redesign implemented and tested.** See [source evidence](#phase-10--wpf-interaction-redesign). The last packaged build is still the Phase 8 internal candidate.

**Phase 8 complete · Internal candidate 0.1.0-rc.2.** The rebuilt installer includes Phase 7. T21 and T22 passed on two clean Windows 11 x64 profiles. All 102 automated tests passed. Live T10 remains pending by request. Unsigned, private testing only.

| Stage | Evidence |
|---|---|
| Phase 0 | Earlier machine check found Visual Studio Community 2026, desktop workload, SDK 11.0.101 and Desktop runtime 10.0.16. Temporary .NET 10 WPF build passed with CLI and Visual Studio MSBuild. Template creation emitted two non-blocking OS-symbol warnings. |
| Phase 1 | User approved [MVP scope](../MVP-PLAN.md). |
| Phase 2 | [Design](architecture.md), [folder map](layout.md), [decisions](decisions/README.md), [Codex setup](codex.md) and [milestone gates](roadmap.md) documented. |
| Phase 3 | Four production projects, two xUnit projects, central package versions, nullable analysis and formatting. [Development commands](development.md) verified below. |
| M1 | [T01–T04](testing.md) passed. The installed offline shell retained the theme and restored the existing window. Uninstall preserved local preferences. |
| M2 | [T05–T08](testing.md) passed. OpenAI and Gemini adapter tests used fake transports. Gemini 3.1 Flash-Lite also produced a saved live rewrite. |
| M3 | Custom text profiles, local Ollama adapter and persistent local-only mode. [T09–T11](testing.md) evidence below. |
| M4 | [T12–T15](testing.md) passed. PDF and TXT review, three assistants, optional profile file access and protected TXT and Markdown export. |
| M5 | [T16–T20](testing.md) passed. Four admitted tasks, one FIFO consumer, Activity controls, tray, startup preference, result alerts and recovery. |
| M6 · Phase 5 | [T23 and T24](testing.md) passed in the integrated test environment. All 98 automated checks passed. |
| M6 · Phase 6 | [T21 and T22](testing.md) passed on the unsigned installer. Verified clean install, upgrade, recovery and both uninstall choices. |
| Phase 7 | Home setup and draft navigation, template examples and shorter output choices, storage management links and About. Verified in the source build. |
| Phase 8 | [T21 and T22](testing.md) passed on RC2, including the installed Phase 7 UI and direct upgrade from RC1. |

## Phase 10 · WPF interaction redesign

2026-12-19 · Windows 11 x64 build 26300, SDK 11.0.101. Local source over 20e8ca0 with the existing audit changes. Release NervOS.dll SHA-256 `4BFE7611F55B52FF044F2524EA716779F944D9F530F5FBC9392C56804658E68B`. Version remains 0.1.0-rc.2. The installer predates this work.

The [updated interaction guide](ux.md) covers the new shell, metadata search, live dashboard, profile directory, review, filtered activity, saved output reader and settings. The existing session, SQLite schema, providers and single-worker limits remain in place. The dashboard counts all profiles and built-ins because readiness can change outside the app. It limits issue reminders to the latest finished task within 24 hours.

- Baseline restore, Release build and full suite passed with 4 unit and 100 integration tests. Final Release build had zero warnings and errors. Final suite passed 4 unit and 102 integration cases with no failures or skips. Formatting and whitespace checks passed.
- T01–T03, T05–T20 and T23–T24 have automated source coverage, including controlled providers, consent, file replacement refusal, read failure recovery, lifecycle races, keyboard navigation and restart. [New checks](testing.md#phase-10-ui-regression-procedure) exercise real WPF windows, synthetic profile identities, filters, keyboard search, draft protection, a full queue and saved selection. One focused run measured 245 ms to restore and index 10,000 synthetic tasks and 11 ms to match all 10,000 by filename in memory. The measurement excludes rendering. History refresh still loads all metadata.
- Reviewed WPF client captures from 700 × 460 dark, 1000 × 660 light and 1440 × 900 light window requests. Screenshot dimensions exclude native chrome and may reflect work-area constraints. The separate DPI checks use both themes and system contrast resources at 100%, 150% and 200%. Normal button text uses a measured 4.5:1 minimum. High contrast checks the Windows brush mapping.
- Corrections during development included a template naming collision, updating the keyboard and comparison journeys to enter New task from the directory, and a Results layout loop caused by scrollbar width changing the split threshold. Early captures timed out until the threshold used a stable width. A concurrent build retried a locked test assembly. Final checks ran sequentially.
- No real user data, live provider traffic, physical monitor or Windows contrast changes, assistive technology session, manual native file picker success, installer work, signing or distribution. Live T10, Phase 9 qualification and packaged T04/T21/T22 remain separate. This evidence applies only to source.

Local evidence is under `artifacts/phase10/` in `verified/` and `screenshots/`.

~~~powershell
dotnet restore NervOS.Desktop.slnx
dotnet format NervOS.Desktop.slnx --no-restore
dotnet build NervOS.Desktop.slnx -c Release --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release --no-build --logger trx --results-directory artifacts/phase10/verified
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
~~~

## Source review after RC2

[Audit and next release](mvp-audit.md) covers the archived baseline and two subsequent source fixes. New regressions reproduced draft replacement and stale output after a failed read against the baseline. Both pass after the changes. The Windows Release build had zero errors and warnings. Four unit and 100 integration cases passed with zero skips. No new installer, signing, live provider traffic or clean-machine qualification. RC2 does not contain these fixes.

~~~powershell
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path artifacts/mvp-audit/regression -v:q
dotnet test NervOS.Desktop.slnx -c Release --artifacts-path artifacts/mvp-audit/regression --no-build --logger trx --results-directory artifacts/mvp-audit/tests
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
~~~

## Handoff

Use the exact RC2 installer below for internal testing. Keep RC1 for upgrade checks. [M3](milestones/M3.md) live T10 remains open for a separately authorized offline Ollama run. Signing and distribution require separate authorization and qualification of the final artifact.

## Phase 8 evidence · 0.1.0-rc.2

2026-12-19 18:34 +05:30 · Local uncommitted source on Windows 11 x64. Stable installation ID, new application and setup version 0.1.0-rc.2, file version 0.1.0.2. Publisher field NervOS. Authenticode NotSigned. SDK 11.0.101 and signed Inno Setup 7.1.1. Self-contained win-x64, AMD64 executable, trimming disabled. Bundled .NET and Windows Desktop 10.0.16, EF Core SQLite and ProtectedData 10.0.16, SQLitePCLRaw 2.1.14 and PdfPig 0.1.16. No dependency or schema change.

**Artifact.** `artifacts/phase8/ac0f1ec044a24c4bbd7f37dfe16988d8/NervOS-Setup.exe` · 69,835,896 bytes. The 492 published files matched their manifest. Only the NervOS assemblies, executable and dependency metadata changed from RC1. No test media, developer data or credential fixtures were packaged.

| File | SHA-256 |
|---|---|
| NervOS-Setup.exe | `E0DA4C35F42EA557C2A084727A157E5CF8811E8F41ABA9C3EEAF1C7D6B1CEDD7` |
| manifest.txt | `7A8380690A89E9E5F5AA89559B131E69CDBAFEA988C10E3161995DFC240FFF80` |
| publish/NervOS.dll | `9462DAF0F12B1B768932D842BBA4B7F27FBA8935EDC2AFFC701C42894AEF9FBC` |
| publish/NervOS.exe | `AF69C70CC95C87A1841DECE3A6584EED89F22F55BF9CF9D25DFE08775B73F779` |

**Regression checks.** Release build passed with zero warnings or errors. TRX reports in `artifacts/phase8/tests/` record 4 unit and 98 integration passes with no failures or skips, including T23 and T24 controlled regressions. The signed compiler produced a fresh unsigned setup after the tests.

~~~powershell
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase8/regression -v:q
dotnet test NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase8/regression --no-build --logger trx --results-directory artifacts/phase8/tests
./installer/Build.ps1
~~~

**Installed qualification.** Used the two disconnected VMware clean baselines from Phase 6. Each booted Windows 11 Enterprise Evaluation x64 build 26300 under a standard account with no SDK, shared .NET runtime, Visual Studio or existing installation. Both [guest checks](../installer/verification/Guest.ps1) verified the SHA-256 above. Serial transcripts in ignored `artifacts/phase8/` use host wall time with a guest UTC suffix.

| Gate | Outcome | Evidence |
|---|---|---|
| T21 · Fresh install | Passed | `keep-1.txt` records cancellation with exit 2, per-user installation, Start entry, optional links off, runtime, SQLite, installed RC2 version, Home setup choices, About, storage, customization, concise output, offline sample, tray restore and notification activation. |
| T22 · Retention | Passed | `keep-1.txt` completed at 18:22. Separate prompt defaulted to keep. Database, migration backup, temporary backup and synthetic DPAPI blob retained identical hashes. Reinstall reopened the saved rewrite without reactivating startup. Silent uninstall also preserved data. |
| T22 · Recovery and removal | Passed | `remove-1.txt` used `-History`. Setup refused running M1 (exit 7). After clean quit, the harness staged a synthetic M4 document database. RC2 migrated the shortcut. Blocking backup creation stopped startup with prior database unchanged. Recovery retained the theme and reopened the historical result. Explicit removal deleted all four owned fixtures. Both profiles preserved TXT and Markdown exports and removed registration, binaries and shortcuts. |
| T22 · Direct prior installer upgrade | Passed | After verifying removal of the later database, the same guest installed the hash-verified RC1, created a synthetic rewrite and upgraded to RC2. The registration changed, the task database hash stayed identical, and the updated UI reopened the result offline with local-only mode intact. Completed at 18:32. |

No failures in these two guest runs. Both VMs powered off and the temporary DVDs were detached and removed. This phase used a loopback fixture for synthetic tasks. No live cloud calls, live T10, signing, publishing or real-user timing study. The earlier limitations on physical accessibility testing and actual sign-in remain.

## Phase 7 evidence · MVP UI/UX refinement

2026-12-19 17:55 +05:30 · Windows 11 x64 · uncommitted Release source build. The desktop assembly in `artifacts/phase7-verified/bin/NervOS.Desktop/release/` has SHA-256 `7AF42A673638EC0FB31ED31A6806F1B73AD2C951D191B061D797E4C2AE24E403`. No new dependencies, schema, saved inputs, provider endpoints or installer changes.

- **Home and Settings (T03, T05, T11, T23).** Welcome is derived from current history and model setup. The sample stays offline. Cloud and local setup shortcuts focus the corresponding Settings controls without making a request. When local-only is enabled, the cloud shortcut focuses privacy settings and keeps cloud inputs blocked. Returning users can resume a draft and see work before setup guidance. Storage shows counts, retention guidance and links to existing per-item controls. About reads the assembly version.
- **Review and customization (T06, T09, T14, T24).** Each built-in shows an input example and expected output. The optional concise format updates instructions and invalidates consent. Customize a copy carries those instructions into a new editable profile. Tests cover all three templates, refused submission after an output change, exact approved prompts at the fake provider, draft preservation, setup routing and storage navigation. See [journey tests](../tests/NervOS.IntegrationTests/CandidateJourneyTests.cs).
- **Regressions (T03, T18, T23, T24).** An early build lost keyboard access to the sample on the first Tab from Home. Restoring it as the first action passed the original keyboard test and four new checks. The lecture walkthrough intermittently timed out saving the first-close tray preference and one cleanup saw an open temporary database. The UI now serializes preference saves with history refreshes. The test checks that the window hides and the preference actually saves, with the original timeout. The precise cause of the intermittent delay was not proven.
- **Final results.** Release build, zero warnings and errors. Ten focused journey and tray cases passed. The full suite passed 4 unit and 98 integration tests with zero failures or skips. Formatting passed. TRX reports are under `artifacts/phase7-verified/focused/` and `artifacts/phase7-verified/evidence/`. Tests used isolated profiles and controlled providers. No live cloud, live T10, installer runs, physical accessibility sessions or first-time user timing study in this phase.

~~~powershell
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase7-verified -v:q
dotnet test tests/NervOS.IntegrationTests -c Release --artifacts-path artifacts/phase7-verified --no-build --filter "FullyQualifiedName~CandidateJourneyTests|FullyQualifiedName~TrayJourneyTests" --logger trx --results-directory artifacts/phase7-verified/focused
dotnet test NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase7-verified --no-build --logger trx --results-directory artifacts/phase7-verified/evidence
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
~~~

## Phase 6 evidence · 0.1.0-rc.1

2026-12-19 · Uncommitted local source on Windows 11 x64 build 26300. No application, dependency or schema changes since Phase 5. SDK 11.0.101, bundled .NET and Windows Desktop 10.0.16, EF Core SQLite and ProtectedData 10.0.16, SQLitePCLRaw 2.1.14, PdfPig 0.1.16. The signed Inno Setup 7.1.1 compiler passed Authenticode validation. [Packaging and guest procedures](release.md) cover tool licensing, installer identity and recovery.

**Artifact.** The exact ignored output directory is `artifacts/phase6/7c39b6ce227344d197c7a3ecf609eb6f/`. Setup reports publisher NervOS, product 0.1.0-rc.1, file 0.1.0.1 and Authenticode NotSigned. The installed app is AMD64, product 0.1.0-rc.1, file 0.1.0.0. The 492-file self-contained payload includes Windows Desktop, native SQLite and notices. All 492 SHA-256 entries matched. Its inventory contains no test assembly, local data, log, key material or private fixture. Lab media, test reports and manifests are outside the payload.

| File | SHA-256 |
|---|---|
| NervOS-Setup.exe · 69,834,403 bytes | `DD6BEA2E00D0455E6E42FA4D60A283D0BFE45471DE1FC733F0359BA33925D9A7` |
| manifest.txt | `F477BA19FF6DCD058054CF21A6E627FCF12EC5084DF974D96F920C412E89701B` |
| publish/NervOS.exe | `2423E7AA906D0C7EB0F3937881EC28498D5BD21D52DDA5E6A6D8ED14F76CE736` |
| publish/NervOS.dll | `B364A218B8D1F5BC4855366F05A77E1F928DE4B5D0D88D7FCA15D6D9858C1052` |
| installer/NervOS.iss | `21C5664630A8BDC9485596DAAB4E3B64B3BF1BAD53E625528018427A2BEA92D8` |
| installer/Build.ps1 | `4DC2A300C47B6855E09A342865FDD848048805637D1C0FF7EED4E2B69F573716` |

**Host checks.** Release build passed with zero warnings and errors. Formatting passed. TRX reports in `artifacts/phase6/tests/` record 4 unit and 94 integration passes, zero failures or skips. These include the Phase 5 T23/T24 tests, SQLite upgrades, interrupted migration rollback, newer-schema refusal, installed-link logic, lifecycle, privacy and controlled journeys. The host tests use the framework-dependent build. Guest checks use the self-contained installer above. No live providers were called.

~~~powershell
./installer/Build.ps1
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase6/regression
dotnet test NervOS.Desktop.slnx -c Release --no-build --artifacts-path artifacts/phase6/regression --logger trx --results-directory artifacts/phase6/tests
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
~~~

**Build corrections.** The initial package filter matched two SQLite assemblies as data files. It now matches database extensions and sidecars. The next check rejected padded Inno version strings. Metadata checks now trim padding and verify publisher and both versions.

**Installed checks.** Both guests used separate fresh VMware disks with Windows 11 Enterprise Evaluation x64 build 26300, standard users, disconnected networking and no shared .NET runtime, SDK or Visual Studio. The source image matched SHA-256 `BC3F24086EBADC94489066B5AD78089E2CF5C3491E90E790BB81A2B199C10E38`. VMware Player provisioned a virtual TPM after a headless provisioning attempt stalled. A separate test DVD supplied the exact hashed installers and synthetic fixtures. VMware discarded guest changes on shutdown. Serial evidence below is relative to ignored `artifacts/phase6/`. Times use host local time (+05:30). Guest clocks used host wall time with a UTC suffix.

- **T21 · Fresh install.** `keep-2.txt` verified the installer identity, cancellation (exit 2 with no installation), per-user registration, Start link, optional shortcuts off, embedded runtimes, notifications and native SQLite. Launched offline, opened the sample, enabled sign-in, closed to tray, restored one process on relaunch and opened the expected saved rewrite via the completion alert. The task used one consented loopback fixture response.
- **T22 · Keep data.** `keep-2.txt` completed at 17:39. Choosing No preserved all four data fixtures byte-for-byte and left exports unchanged. Binaries, shortcuts, registration and process were gone. Reinstall left sign-in disabled and reopened the saved result. Silent uninstall retained the database unchanged.
- **T22 · Upgrade and recovery.** `remove-8.txt` covers the original M1 installer and its actual dark-theme database. RC setup refused replacement while M1 was open (exit 7), then upgraded after clean quit (exit 0), kept the desktop link, migrated the sign-in link and left the database unchanged. Obstructing the backup directory stopped startup with exit 1 and the original database hash intact. Clearing the obstruction allowed the RC to create a backup, migrate and recover the preference. The installed app ran a reviewed synthetic task, opened its saved rewrite from the tray notification and reopened it after reinstall.
- **T22 · Prior history and removal.** `remove-9.txt` completed at 17:15. M1 has no task history. This separate run closed M1 before staging a synthetic four-migration M4 database generated by the [documented procedure](release.md#disposable-test-procedure). The RC recovered from the same backup obstruction and reopened the expected historical document result. After another synthetic task and reinstall, the interactive uninstaller offered separate data removal with No as the default. Selecting Yes removed the database, migration backup, temporary backup, synthetic DPAPI blob, binaries, registration, desktop, Start and sign-in links. The TXT and Markdown export fixtures were unchanged.

**Defects and reruns.** The first VM-tested package (`4150BAF9…`) failed shortcut migration. Its task controls were initialized too early. Setup now restores selections on the first visit to the tasks page. The rebuilt package above passed migration with the same payload manifest. Only its evidence counts. Harness attempts missed owned dialogs, used an unsupported invocation pattern, lacked a dialog helper, missed the startup warning button and non-activating banner, or stopped at the launcher exit before the separate removal prompt. The corrected harness follows native dialogs and waits for actual file and registration checks. The initial M1 run stopped at that launcher exit, so removal evidence comes from the separate completed run. The final success dialog in the removal run remained open while the file checks passed. The harness now dismisses it explicitly.

**Limits.** Internal unsigned testing only. No signing, publication, external distribution, live cloud calls or real Ollama verification. The remembered-key fixture was a synthetic DPAPI blob. The tests checked export preservation with synthetic TXT and Markdown files. The Phase 5 limitations on accessibility hardware, timing and controlled providers still apply.

## Phase 5 evidence · 0.1.0-rc.1

2026-12-19 15:05 +05:30 · Windows 11 x64 build 26300 · SDK 11.0.101 · .NET Desktop 10.0.16 · local uncommitted source. The [central versions](../Directory.Packages.props) include EF Core SQLite and ProtectedData 10.0.16 and PdfPig 0.1.16. SQLitePCLRaw.bundle_e_sqlite3 resolved to 2.1.14. No new package or migration.

**Candidate identity.** Fresh output under `artifacts/phase5-verified/bin/NervOS.Desktop/release/`. PE machine AMD64, product version 0.1.0-rc.1, file version 0.1.0.0, Authenticode NotSigned. The executable and all four NervOS assemblies matched the integration test directory byte for byte by SHA-256. The 58 files include the Windows x64 SQLite library. File inventory found no user database, credential file, test assembly, log or private fixture. Test reports and hash inventory are separate from the application.

| Local evidence | SHA-256 |
|---|---|
| NervOS.exe | `2423E7AA906D0C7EB0F3937881EC28498D5BD21D52DDA5E6A6D8ED14F76CE736` |
| NervOS.dll | `2AFBBA99FA11277581641A5A80182DE7130F108CFBAE4812EDD5F4E011A89991` |
| artifacts/phase5-verified/sha256.txt | `C197409C65BC3D768CF7A7524B835EA71837F10082AFD35A42916434EAFD059F` |

| Gate | Result | Evidence and remaining limits |
|---|---|---|
| T21 · Release install | Pending at Phase 5 | Superseded by Phase 6 above. At this stage no installer was produced, installed or removed. Clean standard-user launch, runtime inclusion and installed activation remain pending. M1 installer evidence applies only to M1. |
| T22 · Upgrade and removal | Pending at Phase 5 | Superseded by Phase 6 above. [SQLite tests](../tests/NervOS.IntegrationTests/PreferencesTests.cs) passed for previous schemas, backup, failed migration rollback and newer-schema refusal. Installed upgrade, cancellation, removal choices, startup cleanup and export preservation across uninstall require separate disposable-machine checks. |
| T23 · Accessibility and privacy | Passed for Phase 5 | [Rendering tests](../tests/NervOS.IntegrationTests/CandidateAccessibilityTests.cs) exercised five pages at 96, 144 and 192 DPI across light and dark themes with normal and high-contrast resources. Verified navigation bounds, action labels, input names and focusability. [Windows automation](../tests/NervOS.IntegrationTests/ShellStartupTests.cs) exercised keyboard navigation, theme persistence and focus after Save As cancellation. WPF DPI and system-color paths were exercised without changing host display or contrast settings. Physical monitor transitions and assistive technology sessions remain unverified. |
| T24 · Product proof | Passed with controlled providers | [Journeys A–E](../tests/NervOS.IntegrationTests/CandidateJourneyTests.cs) passed. Automated journey A took 512 ms from app initialization through opening the saved result, including 306 ms through fake connection setup and 60 ms inside the held fake provider. These timings do not establish real model latency or the ten-minute first-time user target. |

**Retention check.** Synthetic key, input, basename, path and output markers were checked against alerts, settings, connection and task records, events, results and export. No application logs were produced. The key, source text and path stayed out of SQLite. Only the result carried the expected output and basename. Markdown matched the requested output exactly. The notification contained generic text.

**Journeys.** A reviewed a synthetic PDF in Study Buddy, hid the window to tray, activated the result banner, checked ten questions and the separate answer key, exported Markdown and reopened offline. B edited and removed Project Reviewer while preserving the earlier result. C enabled local-only during one running and one waiting cloud task, observed cancellation and rejected late output with no second dispatch. D interrupted unfinished work and reopened the saved result without replay. E verified side-by-side text, navigation cleanup and offline reopening of only the rewrite.

**Failures and fixes.** The initial rendering harness applied DPI before the visual tree existed and left Results empty. It now lays out populated pages before applying and asserting each DPI. Journey C initially lacked an explicit billing warning after switching modes. The revised message explains remaining uncertainty and how to review locally. A first full run failed one 200% rendering check. Overlapping refreshes could return before publishing history. Refreshes now serialize and the harness verifies result availability and waits for WPF layout. Three consecutive runs of all eight candidate tests passed before the clean rebuild. The shell now responds to high-contrast changes, fits the initial work area and restores file-dialog focus.

**Final verification.** Restore, build, formatting verification and EF model check passed. Zero warnings or errors. The two TRX reports in `artifacts/phase5-verified/evidence/` record 4 unit and 94 integration tests passed, zero failures or skips. This includes offline sample, queue races, tray, restart, privacy, extraction and export regressions. T04 installer and T07 live calls were not repeated. No new live cloud or Ollama traffic. Live T10 stays pending by request.

~~~powershell
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~Candidate'
dotnet test tests/NervOS.IntegrationTests -c Release --no-build --filter 'FullyQualifiedName~Candidate'
dotnet restore NervOS.Desktop.slnx
dotnet format NervOS.Desktop.slnx --no-restore
$out = 'artifacts/phase5-verified'
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path $out
dotnet test NervOS.Desktop.slnx -c Release --no-build --artifacts-path $out --logger 'console;verbosity=detailed' --logger trx --results-directory artifacts/phase5-verified/evidence
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release
Get-AuthenticodeSignature "$out/bin/NervOS.Desktop/release/NervOS.exe"
Get-FileHash "$out/bin/NervOS.Desktop/release/NervOS.exe","$out/bin/NervOS.Desktop/release/NervOS.dll"
~~~

## M5 evidence

2026-12-19 14:11 +05:30 · Windows 11 x64 build 26300 · SDK 11.0.101 · local uncommitted Release build. SHA-256 for NervOS.dll `4D3C2A3B223AE02203E2B1D81C80FEE28C4FB400A2B4463AB27284DC53D3F3D5` and NervOS.Infrastructure.dll `DDCE4FC58824BF2E0E92C52A8BD5B517CB8F44E1992903E9A600BFE1449E9229`.

| Gate | Observed result |
|---|---|
| T16 passed | Held the first fake request, queued three and rejected the fifth with queue-full feedback. Filtered by agent and status, verified positions 1–3, cancelled the third submission and observed dispatch order 1, 2, 4. Peak concurrency was one. Timeline and Run again preserved fresh review requirements. |
| T17 passed | Blocked dispatch behind a running request. Disabling or removing a profile, replacing or removing a connection and enabling local-only each cancelled affected waiting tasks and discarded late output. A changed stored revision blocked dispatch. A save barrier verified cancellation could not undo a winning commit. Inline cancellation regression passed. |
| T18 passed | The WPF test hid the window with two tasks, cancelled one, finished the other and clicked the generic banner to reopen the saved result. After deletion the same ID opened Activity. Muting suppressed the next alert. A second process restored the hidden window. The opt-in shortcut was absent by default, created and removed under the isolated Startup directory. |
| T19 passed | Seeded queued, running, cancelling and completed rows in an isolated running instance, terminated its process and reopened twice. Each unfinished row gained exactly one Interrupted event. No replay occurred and the saved result survived. Simulated suspend and timeout produced no automatic retry. |
| T20 passed | Exercised Stay in tray and Cancel and quit with the active count and billing warning. Cancel all rejected late output and preserved previous results. A non-cooperative fake exceeded a 100 ms test drain deadline and further admission stopped. Production allows five seconds on explicit quit and two seconds at session end. Explicit shell quit returned exit code zero. |

Evidence in [QueueTests](../tests/NervOS.IntegrationTests/QueueTests.cs), [TrayJourneyTests](../tests/NervOS.IntegrationTests/TrayJourneyTests.cs), [ShellStartupTests](../tests/NervOS.IntegrationTests/ShellStartupTests.cs) and [PreferencesTests](../tests/NervOS.IntegrationTests/PreferencesTests.cs). EF flagged possible migration data loss. The reviewed forward migration adds queue order, an index and three preferences. The M4 upgrade preserved a document result and filename and backed up the prior schema. Downgrading would discard the added fields.

**Failures resolved.** The first shell run passed five of six tests. New controls had changed keyboard focus order. Restoring Appearance as the first Settings section passed all eight expanded shell tests. A targeted inline cancellation test reproduced a disposed cancellation source. Removing affected waiters before asynchronous cancellation fixed the race. All 13 focused checks then passed. The final suite including the commit barrier passed 4 unit and 86 integration tests with zero failures or skips. Restore, formatting verification and EF model verification passed. The Release build had zero warnings and errors.

**Limits.** [Decision 0007](decisions/0007-lifecycle.md) records the notification fallback. In-process banners expire after 12 seconds and do not persist in Action Center. Results remain available offline. Packaged activation, physical sleep and an actual Windows sign-in were not exercised. No changes to the user's Startup folder, real provider traffic or live T10 test.

Commands run from the repository root included the following. The migration command was used once to generate the migration source files.

~~~powershell
dotnet restore NervOS.Desktop.slnx
artifacts/tools/dotnet-ef migrations add QueueLifecycle --project src/NervOS.Infrastructure --output-dir Persistence/Migrations
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~WritingTests|FullyQualifiedName~LocalModelTests'
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~ShellStartupTests'
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~InlineCancellationCannot'
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~QueueTests|FullyQualifiedName~TrayJourneyTests|FullyQualifiedName~M4Upgrade|FullyQualifiedName~HiddenInstanceRestores'
dotnet format NervOS.Desktop.slnx --no-restore
dotnet build NervOS.Desktop.slnx -c Release --no-restore
dotnet test NervOS.Desktop.slnx -c Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
~~~

## M4 evidence

2026-12-19 13:57 +05:30 · Windows 11 x64 build 26300 · SDK 11.0.101 · local uncommitted Release build. SHA-256 for NervOS.dll `B0FCC388896B1B83B3C98DA706E0A1BF4FBF6E12972046AEA98CBBC79F5CC6AD` and NervOS.Infrastructure.dll `1ED52F4A32E916B4676B7F7328E15D345D514686A9825D71489D429B8D72B2E7`.

| Gate | Observed result |
|---|---|
| T12 passed | WPF file-drop data for a synthetic compressed lecture PDF and a UTF-8 TXT file produced the expected editable text, filename and byte count. Changing the disk file after approval left the single fake submission unchanged. Editing text, removing the file or changing templates revoked consent. Results reopened offline with the basename. The synthetic database scan found neither source text nor full path. |
| T13 passed | Tested 9,999,999 / 10,000,000 / 10,000,001 bytes, 49 / 50 / 51 pages and 19,999 / 20,000 / 20,001 characters. The first two values in each group passed and the third failed. A fake local model with one unit too little context received no chat. Exact fit and one extra unit passed. Locked, malformed, protected, image-only, oversized compressed, mismatched, binary, remote and multiple inputs reached no generation call. |
| T14 passed | Study Buddy requested revision notes, ten questions and a separate key. Document Assistant requested a summary, decisions, actions and explicit unknowns. Verified the fake outputs and historical labels. Writing Assistant retained its side-by-side rewrite and offline result behavior. Embedded instructions produced no additional submission. Custom profile file permission required opt-in and survived restart. |
| T15 passed | Copy captured the exact output. TXT and Markdown matched UTF-8 bytes. Cancelled the actual WPF Save As dialog. Refused replacement preserved the target. Confirmed replacement succeeded. Blocked original, case variant, hard link, alternate stream and read-only targets. Source remained unchanged. Reopened file results required a fresh destination. |

Evidence in [DocumentTests](../tests/NervOS.IntegrationTests/DocumentTests.cs), [LocalModelTests](../tests/NervOS.IntegrationTests/LocalModelTests.cs), [ShellStartupTests](../tests/NervOS.IntegrationTests/ShellStartupTests.cs) and [PreferencesTests](../tests/NervOS.IntegrationTests/PreferencesTests.cs). The additive DocumentResults migration preserved an M3 profile version and privacy setting, defaulted its document permission to false and backed up the prior schema. See [decision 0006](decisions/0006-documents.md) for PdfPig licensing, resource bounds and export controls.

**Test isolation incident.** An initial native Open dialog automation selected an unintended local document. A short excerpt appeared in the failed assertion output. No task was saved or sent to a provider. The temporary test process closed. Removed that automation, restricted test-profile file access to the isolated root and verified rejection outside it with synthetic fixtures. The replacement exercises WPF drop data directly. Successful native Open dialog selection and physical Explorer drag gestures remain unverified. No real provider calls or live T10 runs. PDF reading order and unsupported encodings or filters remain limitations.

The focused document and model checks passed. The initial two-test dialog run had one failure as recorded above. The final suite passed 4 unit and 71 integration tests, zero failed or skipped. Release build had zero warnings and errors. Formatting verification passed and EF found no pending model changes.

~~~powershell
artifacts/tools/dotnet-ef migrations add DocumentResults --project src/NervOS.Infrastructure --output-dir Persistence/Migrations
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~DocumentTests|FullyQualifiedName~LocalBudget' -v:minimal
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~PickerLoads|FullyQualifiedName~ResultsExpose' -v:minimal
dotnet restore NervOS.Desktop.slnx
dotnet format NervOS.Desktop.slnx --no-restore
dotnet build NervOS.Desktop.slnx -c Release --no-restore
dotnet test NervOS.Desktop.slnx -c Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
~~~

## M3 evidence

2026-12-19 13:41 +05:30 · Windows 11 x64 build 26300 · SDK 11.0.101 · local uncommitted Release build. SHA-256 for NervOS.dll `41D332059ED14D2EA22D38A0981C294717926D6CB528FEED34785176E021C1A7` and NervOS.Infrastructure.dll `868DE927A8F783CF0198E337BAB9938926AF014BB5511E14A7CDE628D111FC69`. Synthetic fixtures only, temporary storage and fake provider transports.

| Gate | Observed result |
|---|---|
| T09 passed | Created Project Reviewer, reviewed and ran synthetic text, duplicated it independently, edited and ran version 2. Verified changed instructions at the fake endpoint, disable and re-enable, deletion, retained labels and results after restart. Invalid names, duplicates and unsupported destinations were rejected. |
| T10 simulated pass · live pending | With no cloud key, fake discovery and chat saved results. Stopped service and empty catalog cleared stale choices and produced recovery guidance. Changed digest and inadequate context blocked chat. A stopped local service caused zero cloud submissions even with a connected fake cloud provider. |
| T11 passed | Local-only persisted after restart. Cloud counters stayed at zero during blocked model tests, local listing and generation. Unsafe addresses, redirects, remote models and uncertain locality were rejected. Enabling privacy invalidated old approval, cancelled in-flight checks and discarded late cloud output. |

Automated evidence in [LocalModelTests](../tests/NervOS.IntegrationTests/LocalModelTests.cs), [PreferencesTests](../tests/NervOS.IntegrationTests/PreferencesTests.cs) and [ShellStartupTests](../tests/NervOS.IntegrationTests/ShellStartupTests.cs). The M2 upgrade retained the theme, historical label and result and created a backup of the original two-migration database. EF warned about potential data loss during migration generation. The forward migration adds fields and a table. Reverting it would discard M3 data.

Separate WPF smoke check under an isolated test ID passed. Created and duplicated a profile, disabled the copy and enabled local-only. Test and connect became unavailable while Check Ollama stayed enabled. No live provider was contacted.

From the repository root, restore, format, Release build (zero warnings or errors), tests (4 unit and 59 integration passed, zero failed or skipped), formatting verification and EF model check all passed. EF reported no pending model changes.

~~~powershell
dotnet restore NervOS.Desktop.slnx
dotnet format NervOS.Desktop.slnx --no-restore
dotnet build NervOS.Desktop.slnx -c Release --no-restore
dotnet test NervOS.Desktop.slnx -c Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
~~~

**Outstanding T10 check.** No Ollama runtime was found on PATH or in its default location. No runtime or model was downloaded. With authorization, use a compatible [cloud-disabled Ollama runtime](providers.md#local-ollama), an installed local model, no cloud key and no external network. Run the reviewed profile, reopen its saved result and repeat stopped-service and empty-list checks. Real runtime compatibility and offline generation remain unverified.

## M2 evidence

2026-12-19 13:25 +05:30 · Windows 11 x64 build 26300 · SDK 11.0.101 · Desktop runtime, ProtectedData and EF Core SQLite 10.0.16. Local main had no commits. Final Release NervOS.dll SHA-256 `A0599BBEE1F912CFA88AEDCA234F8FB718CA3237DB2F497804F1BFE39A55F74A`. The user approved [OpenAI and Gemini](decisions/0004-cloud.md) with one active connection. Checks used synthetic text, temporary profiles and fake transports except for the explicitly approved Gemini tests.

| Gate | Evidence |
|---|---|
| T05 passed | Missing and denied keys, session expiry, opt-in CurrentUser DPAPI, damaged blobs, replacement, removal and blocking credential reuse across providers. Gemini model metadata checks succeeded. |
| T06 passed | Cancelled, unapproved, edited, stale and oversized reviews blocked. Duplicate Run shared one in-flight task and made one generation call. Late cancelled output discarded. Fake HTTP checks matched the exact instructions, text, selected endpoint, authentication header and output limit. |
| T07 passed | Compared a real Gemini 3.1 Flash-Lite rewrite against a synthetic original, then closed the app. Reopened the saved text in Results from an isolated database-only copy with no credential blob or connected model. No original appeared. Fake checks verified no extra calls, copy selection via an injected clipboard sink, original clearing, result-only deletion and cascading history deletion with confirmation. The host clipboard was left untouched. |
| T08 passed | Simulated refusal, empty text, rate limit, HTTP errors, timeout, lost or malformed response and SQLite insert failure. No automatic replay or false completion. Save failure left the text available for manual copying. Recovery marked stale tasks interrupted. |

Commands run from the repository root

~~~powershell
artifacts/tools/dotnet-ef migrations add CloudWriting --project src/NervOS.Infrastructure --output-dir Persistence/Migrations
dotnet restore NervOS.Desktop.slnx
dotnet format NervOS.Desktop.slnx --no-restore
dotnet build .\NervOS.Desktop.slnx -c Release --no-restore
dotnet test .\NervOS.Desktop.slnx -c Release --no-build
dotnet format .\NervOS.Desktop.slnx --verify-no-changes --no-restore
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
~~~

Restore, Release build, format verification and model consistency passed. Zero build errors or warnings. Four unit tests and 33 integration tests passed with zero skips. The migration creation command is historical. No packaged M2 build, live OpenAI test or physical network disconnection was exercised.

### Live T07 run and failures

The user entered the Gemini key privately in the isolated app and chose Remember. Three separately authorized synthetic submissions produced three distinct tasks. At 13:18 Gemini 3.6 Flash timed out at 60 seconds. At 13:20 a different reviewed paragraph on the same model received an uncertain response. Both tasks remained Interrupted, with possible provider processing or billing. Neither was replayed. The original failure category did not distinguish transport, HTTP server and parsing failures. Subsequent diagnostics separate those cases.

At 13:22 the user-authorized fresh model check and new review on Gemini 3.1 Flash-Lite completed. The app recorded exactly one saved result across the three tasks. Live-run NervOS.dll SHA-256 `BA754B294073265D390F85D1391A6A9E518D7D138BBD1DD9129084757808E410`. After this run, accessible history rows fixed an automation issue with the visible Open rewrite button. The final build reopened the live result without a connection and passed the new UI regression. No further live calls were made. Evidence is summarized here without secrets, prompts, file paths or generated text.

## M1 evidence

2026-12-19 11:21 +05:30 · Windows 11 x64 build 26300 · SDK 11.0.101 · Desktop runtime 10.0.16 · EF Core SQLite and design tools 10.0.16. Local main had no commits. Release NervOS.dll SHA-256 `5B1F01E63F0504DE1003D92363B919763B038A86335FA42A3921CAB086C6E19D`.

| Gate | Evidence |
|---|---|
| T01 passed | Release built with zero warnings or errors. Four project reference tests and eight integration tests passed with zero skips. WPF opened and exited normally. Formatting passed. |
| T02 passed | Fresh temporary SQLite migrated. Theme changed through Settings and persisted across process restart. Invalid theme rejected. A forced migration failure rolled back with a readable backup. Tested stale lock recovery. A future migration stopped startup, displayed the recovery dialog and left the database byte-identical. |
| T03 passed | Windows UI Automation and keyboard messages exercised Home, My Agents, Activity, Results and Settings. Opened and closed the prerecorded water cycle sample. No database changes or WAL. The sample is static XAML with a visibility toggle. No provider implementation or direct System.Net client references in the four product assemblies. No packet capture. |
| T04 passed | Clean offline installation, Start menu launch, saved theme, single-instance restoration and uninstall verified in VMware. See the guest run below. |

Commands run from the repository root

~~~powershell
dotnet tool install dotnet-ef --tool-path artifacts/tools --version 10.0.16
artifacts/tools/dotnet-ef migrations add InitialPreferences --project src/NervOS.Infrastructure --output-dir Persistence/Migrations
dotnet restore NervOS.Desktop.slnx
dotnet build .\NervOS.Desktop.slnx -c Release --no-restore
dotnet test .\NervOS.Desktop.slnx -c Release --no-build
dotnet format .\NervOS.Desktop.slnx --verify-no-changes --no-restore
dotnet publish src/NervOS.Desktop -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:DebugType=None -o artifacts/publish
dotnet nuget verify artifacts/tools.innosetup.7.1.1.nupkg
artifacts/inno/tools/ISCC.exe /Qp installer/NervOS.iss
Get-FileHash artifacts/installer/NervOS-Setup.exe
Get-AuthenticodeSignature artifacts/installer/NervOS-Setup.exe
~~~

The migration generation command is historical. Do not regenerate it on ordinary builds. For repackaging use an empty publish directory. Used the verified [Tools.InnoSetup 7.1.1 package](https://www.nuget.org/packages/Tools.InnoSetup/7.1.1) extracted under ignored artifacts/inno. ISCC reported 7.1.1 and a valid Authenticode signature. Reviewed [Inno Setup licensing](https://jrsoftware.org/files/is/license.txt) and [signing configuration](https://jrsoftware.org/ishelp/topic_setup_signtool.htm). No compiler installation or signing performed.

Private test only · `artifacts/installer/NervOS-Setup.exe` · file version 0.1.0.1 · 59,292,364 bytes · unsigned, no verified publisher · SHA-256 `27DB125BB119C51AB8E07D11F449DD50496CBD023A234E502279995036714ABE`. The [installer script](../installer/NervOS.iss) registers Start, with desktop and sign-in shortcuts unchecked by default. The payload includes coreclr.dll and e_sqlite3.dll. No database, key, PFX, PDB or log files found in the payload scan. No public distribution.

## T04 clean guest run

2026-12-19, approximately 12:45–12:47 host time (+05:30). The guest clock was unsynchronized and its UTC labels matched host wall time. VMware Workstation Player 16.2.4, two virtual CPUs, 4 GiB RAM, fresh 72 GiB sparse disk, UEFI Secure Boot and virtual TPM. Windows 11 Enterprise Evaluation x64, build 10.0.26300, offline standard account. No Visual Studio or .NET SDK. No NervOS binaries, database, Start link or uninstall registration before setup.

Used [Microsoft evaluation media](https://www.microsoft.com/en-us/evalcenter/download-windows-11-enterprise). The original x64 EN-US ISO matched the [published SHA-256](https://support.microsoft.com/en-us/servicing/os/windows/docs/2026/09/verify-the-authenticity-of-a-windows-11-enterprise-evaluation-iso-file) `BC3F24086EBADC94489066B5AD78089E2CF5C3491E90E790BB81A2B199C10E38`. A working copy used the included no-prompt EFI boot image. The second virtual DVD supplied the guest test script and the unchanged M1 installer. Its SHA-256 matched the host artifact above.

| Step | Observed result |
|---|---|
| Start VM with `vmrun.exe -T player start "<test VM>.vmx" nogui` and run the guest checks at sign-in | Fresh standard account and offline prerequisites passed. Only the disposable guest ran setup and uninstall. |
| `NervOS-Setup.exe /SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART` | Exit 0. Per-user executable, Start menu shortcut and uninstall registration present. Desktop and startup shortcuts absent by default. |
| Launch the installed Start menu shortcut and use Windows UI Automation in Settings | PID 1864 opened in Light. Changed to Dark and verified the save confirmation. Normal close returned 0. |
| Reopen via Start, minimize, launch the shortcut again | PID 3044 reopened in Dark. The same window handle returned to normal with just one NervOS process, PID 3044. Normal close returned 0. |
| `unins000.exe /SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART` | Exit 0. Install directory, Start link, optional shortcuts, registration and running process absent. Separate per-user database still present with identical SHA-256 before and after uninstall. |

Earlier attempts and recovery — Workstation Pro could not start with the available license. Player ran the guest. Windows setup error 0x80070001-0x40030 cleared after explicit GPT partitioning and installation image selection. The first app test stopped after saving Dark because Windows PowerShell returned an empty exit code for a process whose handle it had not retained. Reproduced separately, then retained the handle before close and repeated the entire test on a fresh disk. Only the second run counts. No product or installer changes were needed.

Local evidence under ignored `artifacts/t04/` includes `first-run.txt`, `check.ps1` and the final serial transcript `evidence.txt`. This was a silent installer test with real desktop interactions. The interactive wizard, upgrades, data removal choices, signing and other release gates were outside T04.

Final transcript SHA-256 `0CEEC14C25461D21E4CCB9801AF9F8374E80885EC0522B619ED14B89BB9B529F`. The guest shut down after the test. Verified zero running VMs with `vmrun.exe -T player list`. Detached the temporary installation media and serial output. The offline test VM remains under `artifacts/t04/t04.vmx`.

## Phase 3 checks

Verified 2026-12-19 11:06 +05:30 on Windows 11 x64 build 26300, SDK 11.0.101, Windows Desktop runtime 10.0.16. Local main had no commits. Release NervOS.dll SHA-256 was 65BBB2A7801120A326394B840AF70D47D18582863E9C4B36931FBC3A695A22EA.

| Command from repository root | Result |
|---|---|
| `dotnet restore .\NervOS.Desktop.slnx` | All six projects restored using the SDK's configured NuGet sources and central test package versions. |
| `dotnet build .\NervOS.Desktop.slnx -c Release --no-restore` | Clean and incremental builds passed with zero warnings and errors. |
| `dotnet test .\NervOS.Desktop.slnx -c Release --no-build` | Four direct project reference checks and one integration check passed. Zero failures or skips. The test launched NervOS.exe, checked the window title, closed it and verified exit code 0. |
| `dotnet format .\NervOS.Desktop.slnx --verify-no-changes --no-restore` | Passed without changes. |
| `dotnet run --project .\src\NervOS.Desktop -c Release --no-build` | Observed the NervOS window, requested normal close and verified exit code 0. |

Setup issues resolved during verification

- Template creation reported non-blocking OS symbol warnings. The first solution add duplicated a referenced project and left the solution empty. Adding the two test roots pulled in all four production projects.
- Removed an unnecessary WPF setting from the process-based integration test project after CS0103 on Path. A subsequent incremental build reported missing generated WPF files (CS2001). Ran `dotnet clean .\NervOS.Desktop.slnx -c Release -v:q` and confirmed both subsequent builds passed.

No unresolved Phase 3 failures. No schema, settings, navigation, provider calls, installer or release qualification were part of these checks.

## Phase 2 checks

- Verified 100 local Markdown links across 29 Markdown files. The six milestone briefs and roadmap each cover every acceptance ID exactly once.
- Four skills passed the skill validator. Local Codex CLI prompt preview contained the root instructions and all four skills. The TOML project configuration passed the published OpenAI schema.
- Parsed all four reviewer definitions and checked required fields. Reviewer activation in a trusted new session is unverified. No subagents were launched.
- Git ignore checks covered Visual Studio files, build output, installer output and a synthetic database path. Local repository initialized on main. No commit or remote created during setup.
