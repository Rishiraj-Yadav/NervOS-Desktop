# NervOS Desktop | Verified state

**E10 Plugins and native Gmail implemented in source.** [Setup and use](plugins.md) · [Verification](#e10-plugins). Google Desktop registration required. Live Google access unverified.

**E9 remote text agents implemented in source.** [Connect a remote agent](remote-agents.md) or see [verification](#e9-remote-agents). No database migration. Installer unchanged.

**E8 guided workflows and local change review implemented in source.** [Try the workflow builder](workflows.md) or see [verification](#e8-guided-workflows). No database migration. Installer unchanged.

**E7 offline template catalog and reviewed updates implemented in source.** [Try the library and rollback](catalog.md) or see [verification](#e7-template-catalog). Includes an additive SQLite migration. Installer unchanged.

**E6 declarative .nervos package installation and export implemented in source.** [Try Reading notes](packages.md) or see [verification](#e6-agent-packages). Includes an additive SQLite migration. Installer unchanged.

**E5 local discovery and adapters implemented in source.** [Try a local app](local-discovery.md) or see [verification](#e5-local-discovery). Installer unchanged. No new database migration.

**E4 Python SDK implemented in source.** [Try Reading Helper](../sdk/python/README.md) or see [verification](#e4-python-sdk). No additional migration. Installer unchanged.

**E3 connected local text app implemented in source.** See [verification](#e3-connected-local-app) and [try the word counter](local-app.md). SQLite upgrade required. Installer unchanged.

**E2 guided agent setup and instance limits implemented in source.** See [E2 verification](#e2-guided-agent-setup). Includes an additive SQLite migration. Installer unchanged.

**E1 unified agent registry and management implemented in source.** See [E1 verification](#e1-unified-agent-registry). Includes a SQLite upgrade. Installer unchanged.

**AI Agent Task Manager and System Monitor implemented in source.** See [verification](#task-manager-and-system-monitor). New SQLite migration. Installer unchanged.

**Phase 16 MCP gateway and external tools implemented and tested in source.** See [gateway evidence](#phase-16-mcp-gateway). The last packaged installer remains unchanged.

**Phase 15 guided multi-step runs implemented and tested in source.** See [run evidence](#phase-15-guided-runs). This build adds a database migration. Older builds reject the upgraded database. The last packaged installer remains unchanged.

**Phase 14 File Organizer implemented and tested in source.** See [file move evidence](#phase-14-file-organizer). The last installer is unchanged.

**Phase 13 local tools implemented and tested in source.** See [approval evidence](#phase-13-local-tools). The installer remains unchanged.

**Phase 12 in-process engine implemented and tested in source.** See [engine evidence](#phase-12-engine-foundation). The last packaged build is still the Phase 8 internal candidate.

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

## E10 plugins

[Decision 0023](decisions/0023-plugins.md), [E10-01–05](testing.md#e10-plugins) and [setup and usage](plugins.md). Gmail is the first native connector. Users can select a native text agent and authorize a search. The model only sees excerpts after separate review and approval. The other directory entry opens existing MCP management. No database migration, new package, remote credential sharing or installer changes.

The baseline Release suite passed 248 tests under `artifacts/e10/baseline`. A running app held the default Release assemblies during an intermediate build. Alternate output `-p:BaseOutputPath=bin/E10/` changed fixture-relative paths. In the first full alternate run 14 of 254 failed, including 12 sample and SDK path failures, a prefilled synthetic draft that required interactive confirmation and the new keyboard stop. A focused run exposed the draft assertion. The test now checks preservation before explicitly clearing that draft. Added keyboard coverage for Plugins and a desktop registration check. The corrected alternate path `-p:OutputPath=bin/E10Release/net10.0-windows/` passed 255 tests under `artifacts/e10/final`. Fixed new-file whitespace and imports after the initial format check. Rebuilt using the regular Release path once available.

The final regular Release build passed with zero warnings and errors. All 7 unit and 248 integration tests passed with zero skips. Formatting verification, migration parity, diff checks, Ruff, pip, 16 Python tests, adapter examples and one Node test passed.

Inspected six WPF captures under `artifacts/e10/screenshots` with synthetic Gmail and model data. These cover the directory, connection, preview, narrow dark mode, high contrast and agent review. The OAuth tests used actual temporary loopback sockets and synthetic Google endpoints. No personal Google account, external provider, private credentials or mail was used. No Google registration was provisioned. Live Google interoperability, public app verification, independent security review, physical assistive technology and installer qualification remain outstanding.

```powershell
dotnet build NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-build --logger trx --results-directory artifacts/e10/release
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
git diff --check
artifacts/e5/venv/Scripts/ruff.exe check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/ruff.exe format --check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/python.exe -m pip check
artifacts/e5/venv/Scripts/python.exe -I -m unittest discover -s sdk/python/tests
artifacts/e5/venv/Scripts/python.exe -I sdk/python/tests/verify_examples.py
Set-Location sdk/javascript
node --test
```

## E9 remote agents

[Decision 0022](decisions/0022-remote-agents.md) and [E9-01–06](testing.md#e9-remote-agents) cover one explicitly approved outbound text agent. [Connection instructions and operator requirements](remote-agents.md) describe the public IPv4, port 443 and dedicated TLS certificate requirements. Pairing uses a temporary, single-use secret and the grant lasts at most ten minutes. The server must enforce one-time consumption. No discovery of remote agents, secret storage, automatic fallback, SDK listener changes, database migration or installer changes.

Before edits the Release baseline passed 7 unit and 228 integration tests using the commands below with `artifacts/e9/baseline`. An intermediate test build ran while the shared fixture was being extended and lacked its new synthetic secret constant. With that fixture complete, the first focused run passed 30 of 32. Both desktop journeys caught a race between the paired flag and the task editor refresh. Keeping the busy state through refresh fixed both. The focused rerun passed 32 of 32. Added two more regressions for preflight privacy revocation and cancellation confirmation. The first full run in `artifacts/e9/verified` passed 247 of 248. The existing architecture test caught a System.Net reference from parsing IP addresses in Core. Switched Core to strict four-part decimal validation and expanded invalid-input tests. Checked the compiled assembly and 256 address variants offline. The extra check initially misclassified 172.21 as public. After correcting that expectation, it passed with 220 accepted and 36 refused. The final Release build passed with zero warnings and errors. All 7 unit and 241 integration tests passed with zero skips, including the unchanged architecture test and 13 remote cases. Migration parity, formatting and whitespace checks passed. Separate checks passed 16 Python tests, one Node test, Ruff, pip dependency checks and synthetic adapter interoperability.

Inspected nine isolated WPF captures under `artifacts/e9/screenshots`. They cover local and remote setup, pairing, task review, narrow dark and high-contrast layouts, progress, result and remote profile. The TLS fixture substitutes a loopback socket before connection. No real public endpoint, provider, user credentials or third-party deployment was used. Live interoperability, independent operator security review, physical assistive technology, full keyboard-only and multi-DPI testing, first-use timing and installer qualification remain unverified.

```powershell
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~Remote|FullyQualifiedName~Companion' --logger trx --results-directory artifacts/e9/targeted -v:minimal
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~Remote|FullyQualifiedName~Companion' --logger trx --results-directory artifacts/e9/retry -v:minimal
dotnet build NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-build --logger trx --results-directory artifacts/e9/final
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
./artifacts/e9/core-check.ps1
artifacts/e5/venv/Scripts/ruff.exe check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/ruff.exe format --check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/python.exe -m pip check
artifacts/e5/venv/Scripts/python.exe -I -m unittest discover -s sdk/python/tests -v 2>&1 | Tee-Object -FilePath artifacts/e9/python.txt
artifacts/e5/venv/Scripts/python.exe -I sdk/python/tests/verify_examples.py | Tee-Object -FilePath artifacts/e9/adapters.txt
Set-Location sdk/javascript
node --test | Tee-Object -FilePath ../../artifacts/e9/node.txt
```

## E8 guided workflows

[Decision 0021](decisions/0021-workflows.md) and [E8-01–05](testing.md#e8-guided-workflows) cover local change review and custom steps for built-in text agents. The offline integration takes a single unified text diff. It cannot access a repository, apply a patch or post a comment. A separate user choice copies the reviewed text to the draft. Each step uses the original queue and a fresh approval. The plan stays in memory. No migration or installer change.

The pre-change baseline passed 7 unit and 223 integration tests with the same Release commands below using `artifacts/e8/baseline`. The first targeted test build referenced a private scroll viewer. After switching to the existing visual lookup, the WPF test clicked before layout completed. Waiting for layout fixed the test and all four targeted checks passed. A fifth test covers suspend. The final Release build had zero warnings and errors. All 7 unit and 228 integration tests passed with zero skips. EF model parity, formatting and whitespace checks passed. Separate checks passed 16 Python tests, one Node test, Ruff, pip dependency checks and synthetic adapter interoperability.

Reviewed eight synthetic WPF screenshots under `artifacts/e8/screenshots` including the file tool, preview, change summary, builder, both step approvals, completed run and high contrast. The test uses a temporary profile and fake provider. The sample check exercised the compiled parser with 1, 5, 40 and 80 file sections and a five-step plan. No live provider or real repository, manual system file picker, independent first-use timing, full keyboard-only journey, physical screen reader, multi-DPI hardware or installer qualification.

```powershell
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~WorkflowTests' --logger trx --results-directory artifacts/e8/targeted -v:q
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~WorkflowTests' --logger trx --results-directory artifacts/e8/retry -v:minimal
dotnet build NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-build --logger trx --results-directory artifacts/e8/verified
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
./artifacts/e8/sample-check.ps1
artifacts/e5/venv/Scripts/ruff.exe check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/ruff.exe format --check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/python.exe -m pip check
artifacts/e5/venv/Scripts/python.exe -I -m unittest discover -s sdk/python/tests -v 2>&1 | Tee-Object -FilePath artifacts/e8/python.txt
artifacts/e5/venv/Scripts/python.exe -I sdk/python/tests/verify_examples.py | Tee-Object -FilePath artifacts/e8/adapters.txt
Set-Location sdk/javascript
node --test | Tee-Object -FilePath ../../artifacts/e8/node.txt
```

## E7 template catalog

[Decision 0020](decisions/0020-template-catalog.md) and [E7-01–05](testing.md#e7-template-catalog) cover six embedded templates, offline search and filters, local retention by choice, per-copy upgrades and one reviewed rollback. New access starts off. Pinned copies, saved results, tool approval invalidation and failed writes were exercised with synthetic data. The previous schema was migrated with the existing backup path.

The initial suite passed 224 .NET tests. Its subsequent EF check ran against an intermediate build during schema work and reported a pending change. Model parity passed after building the migration. A targeted negative test caught preview access before validating a missing rollback point. Moved validation into change construction and passed the targeted rerun. The final Release build had zero warnings and errors. All 7 unit and 223 integration tests passed with zero skips. Formatting and whitespace checks passed. Separate checks passed 16 Python tests, one Node test, Ruff, pip dependency checks and synthetic adapter interoperability.

Reviewed ten isolated WPF captures under `artifacts/e7/screenshots`, including the catalog, search, install, update, comparison, rollback, dependency notice, narrow dark and high-contrast states. No live providers, real user packages, manual system picker, independent first-time tester, physical assistive technology or multi-DPI hardware qualification. No marketplace, publisher verification, network updates, packaging or installer changes.

```powershell
dotnet build NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-build --logger trx --results-directory artifacts/e7/verified
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
artifacts/e5/venv/Scripts/ruff.exe check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/ruff.exe format --check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/python.exe -m pip check
artifacts/e5/venv/Scripts/python.exe -I -m unittest discover -s sdk/python/tests -v 2>&1 | Tee-Object -FilePath artifacts/e7/python.txt
artifacts/e5/venv/Scripts/python.exe -I sdk/python/tests/verify_examples.py | Tee-Object -FilePath artifacts/e7/adapters.txt
Set-Location sdk/javascript
node --test | Tee-Object -FilePath ../../artifacts/e7/node.txt
```

## E6 agent packages

[Decision 0019](decisions/0019-agent-packages.md) and [E6-01–05](testing.md#e6-agent-packages) cover the data-only template format, installation, independent native profiles, removal and sanitized export. Package labels are unverified and a template cannot run code. The new nullable PackageJson column preserves the original definition separately from each copy's edits. Existing profiles keep their IDs and settings.

The baseline passed 218 .NET tests. The expanded Release suite passed 7 unit and 217 integration tests with no skips, including both opt-in SDK journeys. Nine targeted package and setup checks passed. The WPF journey used temporary storage and synthetic data. It exercised the real file adapter by supplying paths at the picker boundary. Captures in `artifacts/e6/screenshots` cover rejection, review, access, saved agent, Installed filter, profile, export and a second installation. Visual inspection caught a stale model summary. The corrected summary and invalidation of approval after changes have regression assertions.

Release built without warnings or errors. Initial formatting verification flagged whitespace, import ordering and migration encoding. Corrected these and verified formatting, EF model parity and whitespace. The synthetic migration check verified a ten-migration backup, and an injected SQLite abort left no partial profile. The separate adapter checks passed 16 Python tests and one Node test. LangChain and loopback Node interoperability, wrong-pin refusal, Ruff, pip consistency and npm audit passed.

```powershell
dotnet build NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-build --logger trx --results-directory artifacts/e6/verified
undefined
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
artifacts/e5/venv/Scripts/ruff.exe check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/ruff.exe format --check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/python.exe -I -m unittest discover -s sdk/python/tests -v
artifacts/e5/venv/Scripts/python.exe -I sdk/python/tests/verify_examples.py
artifacts/e5/venv/Scripts/python.exe -m pip check
Push-Location sdk/javascript
node --test
npm.cmd audit --omit=dev
Pop-Location
```

No live model account, real user files, manual operating-system picker interaction, physical multi-DPI or assistive technology qualification. No installer changes. Export checks cannot detect every secret in prose. Catalog updates, signing and rollback remain outside E6.

## E5 local discovery

[Decision 0018](decisions/0018-local-discovery.md) and [E5-01–05](testing.md#e5-local-discovery) cover temporary opt-in agent listings, manual pairing, separate Ollama and MCP routes, a LangChain text Runnable and the documented HTTPS adapter with a Node implementation. Desktop does not start SDKs or scan processes or ports. Discovery is limited to 16 Windows session slots and grants no execution rights.

The source baseline passed 214 .NET tests. The final Release build had zero errors and warnings. All 7 unit and 211 integration tests passed with no skips, including manual pairing against SDK 0.1.0 and discovery against 0.2.0. The targeted discovery filter passed 20 integration tests. The Windows journey used a separate mapping prefix and isolated storage. Inspected light and compact dark layouts, including empty, listed, selected, approval and saved result states. Captures are in `artifacts/e5/screenshots`.

Python 3.14.7 passed 16 tests and Node 22.23.2 passed one test. Synthetic interoperability checks completed with LangChain Core 1.9.6 and a real loopback Node listener. Ten valid requests and ten incorrect pin trials ran without socket warnings after allowing the bridge to finish closing TLS. No unexpected handler call, retry or redirect was observed. npm reported zero known vulnerabilities in the installed production dependencies. Ruff, pip dependency consistency, EF model parity, .NET formatting and whitespace checks passed.

During development a WPF test ran ahead of rendering, a duplicated XAML control name prevented a build and the updated example passed an unsupported argument to the older SDK. The test now waits for the usable button, the names are unique and manual startup uses the existing invocation. An initial npm invocation used the wrong working directory. Running from sdk/javascript succeeded. Final verification used

```powershell
dotnet build NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true -p:AdapterTests=true --no-build --logger trx --results-directory artifacts/e5/verified
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
artifacts/e5/venv/Scripts/ruff.exe check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/python.exe -I -m unittest discover -s sdk/python/tests -v 2>&1 | Tee-Object -FilePath artifacts/e5/python.txt
artifacts/e5/venv/Scripts/python.exe -I sdk/python/tests/verify_examples.py | Tee-Object -FilePath artifacts/e5/adapters.txt
artifacts/e5/venv/Scripts/ruff.exe format --check sdk/python/tests sdk/python/nervos_agent sdk/python/examples
artifacts/e5/venv/Scripts/python.exe -m pip check
Set-Location sdk/javascript
node --test | Tee-Object -FilePath ../../artifacts/e5/node.txt
npm.cmd audit --omit=dev
```

See the [test setup](testing.md#e5-local-discovery) for dependencies. No external providers, user applications, physical assistive technology, multi-DPI hardware or installer qualification. The JavaScript example requires a separately started Python bridge. API and framework handlers cannot promise cancellation. The examples use no model billing or provider accounts.

## E4 Python SDK

The [SDK](../sdk/python/README.md) supports one externally started Python text agent, progress, saved results and optional cooperative cancellation. Desktop reports idle disconnects on refresh, requires fresh pairing and keeps different certificate identities separate. The existing E3 example continues to use the base scope.

Verified on Windows with Python 3.14.7 and isolated synthetic data. The baseline passed 209 .NET tests. The first expanded run lost the Quit button on a redundant second lookup in the existing shutdown test. After reusing the located button, Release built with zero errors or warnings and all 7 unit and 207 integration tests passed with no skips. The opt-in WPF journey exercised a real Python process, cancellation, a subsequent successful task, saved result, process exit and re-pairing. Reviewed eight captures under `artifacts/e4/screenshots`. All 11 installed-package Python tests passed. The compatibility checker completed both E3 and Python tasks and confirmed Python cancellation. Ruff, pip dependency check, EF model parity, .NET formatting and whitespace checks passed.

```powershell
artifacts/e4/venv/Scripts/ruff.exe check sdk/python/nervos_agent sdk/python/examples sdk/python/tests
artifacts/e4/venv/Scripts/ruff.exe format --check sdk/python/nervos_agent sdk/python/examples sdk/python/tests
artifacts/e4/venv/Scripts/python.exe -m pip install --no-build-isolation --no-deps --disable-pip-version-check ./sdk/python
artifacts/e4/venv/Scripts/python.exe -m pip check
artifacts/e4/venv/Scripts/python.exe -I -m unittest discover -s sdk/python/tests -v 2>&1 | Tee-Object -FilePath artifacts/e4/python-tests.txt
dotnet build NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release -p:PythonSdkTests=true --no-build --logger trx --results-directory artifacts/e4/final
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
```

See [E4-01 through E4-05](testing.md#e4-python-integration) for clean setup. No live provider, third-party app, other Python version, physical multi-DPI or assistive technology qualification. Pairing does not sandbox a developer's code. A stopped app may appear connected until the next visible refresh. No installer changes.

## E3 connected local app

2026-12-22 · Local source over a5d844c. [E3-01–05](testing.md#e3-local-application) cover one session-only TLS companion with a user-entered certificate pin and expiring code, one reviewed text request at a time, progress, saved results and disconnect. [Decision 0016](decisions/0016-local-app.md) records the narrow boundary. [Migration](database.md#e3-connected-attempts) adds a correlation ID to external attempts. The example is a separately started test project. It is never launched or installed by the desktop.

The baseline passed 7 unit and 185 integration tests. The initial real loopback test failed at TLS setup. A diagnostic run stopped the isolated test host while tracing that failure. The fixture now imports its generated certificate with a Windows-compatible key. The production client still requires the pinned certificate. The expanded focused suite passed all 17 cases. In the first complete regression run the tray test caught a change to the billing warning. The warning was restored alongside explicit disconnect wording.

```powershell
dotnet build NervOS.Desktop.slnx -c Release -v:q
artifacts/tools/dotnet-ef migrations add ConnectedAttempts --project src/NervOS.Infrastructure --output-dir Persistence/Migrations --configuration Release
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter FullyQualifiedName~Companion --logger trx --results-directory artifacts/e3/expanded -v:minimal
dotnet format NervOS.Desktop.slnx --no-restore
dotnet build NervOS.Desktop.slnx -c Release --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release --no-build --logger trx --results-directory artifacts/e3/final
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
```

Final Release build passed with zero warnings and errors. All 7 unit and 202 integration tests passed with zero skips, including tray shutdown. EF reported no pending model changes. Formatting verification and git diff --check passed. An additional PowerShell smoke check launched the standalone Release CompanionFixture process and used the built Infrastructure client to verify the TLS handshake, pairing, check, acceptance, progress and a matching three-word result. No external model was used.

Local TRX reports, separate-process smoke script and WPF screenshots are under `artifacts/e3/`. Inspected the connection, pairing, review, compact dark layout, high-contrast palette, progress, completion and profile. The WPF fixture uses the same WordCounter class as the console app over an actual loopback TLS socket and a temporary database. No third-party integration, external provider, physical assistive technology, multi-DPI or first-time user timing trial and no installer qualification. App identity depends on the trusted origin of the copied address. Disconnect does not cancel external work, enforce external fees or reconcile uncertain attempts. The next connection requires pairing again.

## E2 guided agent setup

2026-12-22 · Local source over a5d844c. [E2](ecosystem-plan.md) reuses the profile editor for blank or starter-based creation. Six icon choices, optional document access, tool restrictions and per-agent call, duration and USD limits are saved with the profile. Shared limits still apply. External tools start off in new blank setups. Saving never submits a task. See [decision 0015](decisions/0015-create.md), [upgrade](database.md#e2-profile-settings) and [E2-01–05](testing.md#e2-guided-setup).

The baseline passed 7 unit and 177 integration tests. Two shell automation checks timed out during export focus recovery and keyboard navigation. ShellStartupTests now runs in the existing Windows lifecycle collection to isolate it from competing UI tests. During development, a missing test import was fixed and a budgeted success fixture was given synthetic prices after a correct refusal. An intermediate full run timed out when opening a copy with an unsent draft prompted for confirmation. The task form now asks when saving that copy. Cancelling the editor keeps the original draft. A regression checks this behavior.

```powershell
artifacts/tools/dotnet-ef migrations add AgentOptions --project src/NervOS.Infrastructure --output-dir Persistence/Migrations --configuration Release
dotnet format NervOS.Desktop.slnx --no-restore
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter "FullyQualifiedName~AgentSetup|FullyQualifiedName~AgentBudgets|FullyQualifiedName~AgentLimits|FullyQualifiedName~AgentTimeout" -v:minimal --logger trx --results-directory artifacts/e2/targeted
dotnet build NervOS.Desktop.slnx -c Release --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release --no-build --logger trx --results-directory artifacts/e2/final
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
```

Final Release build passed with zero warnings and errors. All 7 unit and 185 integration tests passed with zero skips, including both baseline timeouts and the updated draft journey. EF found no pending model changes. Formatting verification and git diff --check passed.

The focused E2 run passed all six cases, including old database upgrade, persisted edits, approval isolation and queued limits. Inspected synthetic WPF captures of creation, Advanced, compact dark layout and the saved task form. Local reports and PNGs are under `artifacts/e2/`. No live providers, private data, physical assistive technology or installer checks were used. Estimates remain subject to the shared rate assumptions and provider reporting.

## E1 unified agent registry

2026-12-22 · Local source over a5d844c. [E1](ecosystem-plan.md) covers four built-ins and custom profiles. My Agents, search and Task Manager share a profile. History and usage follow stable identity. Home links to filtered activity and estimates. Queue positions exclude held tasks. [Upgrade and recovery](database.md#e1-stable-keys) covers exact legacy mappings and collision rollback.

The initial Release baseline passed 7 unit and 174 integration tests. A SQLite file remained locked during RedesignTests cleanup. The fixture now drains pending reloads before disposing its temporary storage. An intermediate navigation assertion searched the tab header instead of the displayed page. The corrected journey exercises the Home filter, profile return, keyboard focus, unsent draft and targeted cancellation.

A repeat run exposed intermittent Windows automation failures during local-only setup and welcome-page focus. The local-only test now invokes the enabled element it found in a single lookup. The welcome focus assertion is unchanged.

Final full run passed 7 unit and 179 integration tests with zero skips. All three focused UI checks passed again. EF reported no pending model changes. Formatting initially reported LF endings. After normalizing line endings only, formatting verification, whitespace checks and the Release rebuild passed with zero warnings and errors. Inspected light and dark synthetic screens including narrow profiles, Home, My Agents, Task Manager, organizer, Activity and Results.

```powershell
dotnet build NervOS.Desktop.slnx -c Release --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release --no-build --logger trx --results-directory artifacts/e1/verified
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
undefined
```

Synthetic WPF captures and test reports are under `artifacts/e1/` locally. See [registry checks](testing.md#e1-registry). No live provider, physical assistive technology, installer or external agent qualification was performed. No E2 package or external runtime support is included.

## Ecosystem assessment · planning only

2026-12-22 · [Create, Install and Connect plan](ecosystem-plan.md) compared the proposed ecosystem with the working source over `a5d844c`. E1–E9 are proposed work. No app, schema or installer changes were made for this assessment. The source baseline passed with zero build warnings or errors, 7 unit and 175 integration tests passed, zero skips and clean formatting verification. Existing synthetic WPF captures informed the review. Live providers, external agent interoperability, physical accessibility and installer qualification were outside this check.

~~~powershell
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path artifacts/ecosystem-review -v:q
dotnet test NervOS.Desktop.slnx -c Release --artifacts-path artifacts/ecosystem-review --no-build --logger trx --results-directory artifacts/ecosystem-review/results
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
~~~

## Task Manager and System Monitor

2026-12-20 · Windows x64 source build over the uncommitted Phase 12–16 work. [Decision 0013](decisions/0013-monitor.md) records the measurement and policy boundaries. Open Task Manager from Home, My Agents or Activity and System Monitor from Task Manager or Settings. Agent profiles include tasks, recent results, tool decisions, permissions, usage and an explanation of memory behavior. Chat requires separate approval for each message. The output folder command is available after a successful export this session.

- [TM-01 through TM-06](testing.md#task-manager-regression-checks) cover the additive migration, provider counts, budgets, queue controls, reviewed chat, profiles and monitor. The baseline passed 174 tests. Release passed with zero warnings and errors. All 7 unit and 175 integration tests passed without skips. EF reported no pending changes. Formatting verification and git diff checks passed.
- Visually inspected light and narrow dark WPF captures using temporary databases and synthetic model responses. Corrected dark text contrast, numeric field sizing and an initial nullable warning. Observed live CPU, physical memory and GPU counters. Verified queued cancellation from the action menu while another agent was running.
- Active capacity is 1–4 with one sequential worker. Deadlines request cancellation after dispatch. Pauses apply to eligible waiting model tasks. Schedules, separately hosted agents, per-agent hardware counters and persistent conversational memory remain unavailable. Costs are estimates from one user-entered rate pair. No new model requests are made to monitor usage. Older builds reject the new schema. No real provider billing, physical game or power changes, Explorer launch, assistive device or installer qualification was tested.

~~~powershell
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path artifacts/monitor/baseline -v:q
dotnet test NervOS.Desktop.slnx -c Release --artifacts-path artifacts/monitor/baseline --no-build --logger trx --results-directory artifacts/monitor/before
artifacts/tools/dotnet-ef migrations add AgentUsage --project src/NervOS.Infrastructure --output-dir Persistence/Migrations --configuration Release
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter "FullyQualifiedName~QueueTests|FullyQualifiedName~LocalModelTests|FullyQualifiedName~CloudClientTests|FullyQualifiedName~PreferencesTests" -v:q
dotnet restore NervOS.Desktop.slnx
dotnet format NervOS.Desktop.slnx --no-restore
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter "FullyQualifiedName~ManagerDesktop" -v:minimal
dotnet build NervOS.Desktop.slnx -c Release --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release --no-build --logger trx --results-directory artifacts/monitor/final
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
~~~

## Phase 16 MCP gateway

2026-12-20 · Windows x64 source verification over the existing uncommitted Phase 12–15 work. The user selected MCP gateway and external tools as the scope of this phase. [Decision 0012](decisions/0012-mcp.md) records the new outbound trust boundary. Open External tools from My Agents, agent details or Settings. The user connects a trusted server on 127.0.0.1, enters values and approves one operation in Activity. Local-only mode blocks MCP. No schema, package or installer changes.

- Baseline Release build and all 151 existing tests passed. Corrected an intermediate C# field keyword conflict and a stale input validation message. All 23 [MCP checks](testing.md#phase-16-mcp-gateway) passed. Final Release build had zero warnings and errors. All 7 unit and 167 integration tests passed with no skips. EF reported no pending model changes. Formatting and whitespace verification passed.
- Inspected five WPF captures covering connection, inputs, approval, response and narrow dark layout. The production HTTP client exercised a synthetic loopback server for discovery, execution and redirect refusal. Simulated responses exercised JSON and streamed events across 2025 and 2026 protocol paths. No external process, real model or third-party service was used.
- Scope is a user-operated subset of Streamable HTTP for one trusted local server per session. No credentials, remote hosts, stdio launches, nested schemas or automatic model-initiated calls. External servers can cause side effects. No independent vendor compatibility, physical accessibility or installer qualification is claimed.

~~~powershell
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase16/baseline -v:q
dotnet test NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase16/baseline --no-build --logger trx --results-directory artifacts/phase16/before
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter FullyQualifiedName~McpTests --logger 'console;verbosity=normal'
dotnet restore NervOS.Desktop.slnx
dotnet format NervOS.Desktop.slnx --no-restore
dotnet build NervOS.Desktop.slnx -c Release --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release --no-build --logger trx --results-directory artifacts/phase16/after
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
~~~

## Phase 15 guided runs

2026-12-20 · Windows x64 source verification over the existing uncommitted Phase 12–14 work. [Decision 0011](decisions/0011-guided-steps.md) records the three built-in plans, per-step review and separate queue admissions. One guided run can be open. Waiting steps expire at sleep or exit. Each stored result has a step label and links to other saved results in the same run.

- Baseline passed with 132 tests. The 17 initial step checks passed. The expanded focused set passed all 26 checks. Final Release build passed with zero warnings and errors. All 7 unit and 144 integration tests passed with no skips. Formatting verification, database model consistency and whitespace checks passed.
- [Checks](testing.md#phase-15-guided-runs) include repeated approval, unrelated queue work, cancellation, uncertain outcomes, failed persistence, late delivery, source deletion, privacy and model changes, local-only routing and migration from QueueLifecycle with backup verification. Inspected the start, review, Activity, next step, completion and linked Results WPF captures in light and narrow dark layouts.
- The GuidedSteps migration adds three nullable fields to Tasks. Existing rows keep null labels. Use the migration backup when testing rollback with an earlier build. No real profile was upgraded. Verification used synthetic inputs and controlled cloud and local model responses. Live providers, screen readers, physical displays, installer qualification and distribution remain unverified.

~~~powershell
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase15/baseline -v:q
dotnet test NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase15/baseline --no-build --logger trx --results-directory artifacts/phase15/before
dotnet test tests/NervOS.IntegrationTests -c Release --filter FullyQualifiedName~StepRunTests --no-restore -v:minimal
dotnet test tests/NervOS.IntegrationTests -c Release --no-restore --filter 'FullyQualifiedName~StepRunTests|FullyQualifiedName~GuidedRunKeepsLocal|FullyQualifiedName~PreferencesTests' --logger 'console;verbosity=normal'
dotnet restore NervOS.Desktop.slnx
dotnet format NervOS.Desktop.slnx --no-restore
dotnet build NervOS.Desktop.slnx -c Release --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release --no-build --logger trx --results-directory artifacts/phase15/after
artifacts/tools/dotnet-ef migrations has-pending-model-changes --project src/NervOS.Infrastructure --configuration Release --no-build
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
~~~

The global dotnet ef command was unavailable. Generated the migration once with the existing repository tool using `artifacts/tools/dotnet-ef migrations add GuidedSteps --project src/NervOS.Infrastructure --output-dir Persistence/Migrations --configuration Release`.

## Phase 14 File Organizer

2026-12-20 · Windows x64 source verification over the existing uncommitted Phase 12 and 13 work. [Decision 0010](decisions/0010-organizer.md) records a user-selected batch of up to 25 files, seven categories, single-use approval and separately reviewed undo. The agent is available through My Agents and search. It works offline without a model. No installer or schema changes.

- Baseline Release build passed and 121 tests passed. All 11 [organizer checks](testing.md#phase-14-organizer-checks) passed, including real local moves, undo, conflicts, changed files, interruption, denied access, replay, hard links and WPF navigation.
- Final Release build passed with no warnings or errors. All 7 unit and 125 integration tests passed with no skips. Formatting and whitespace verification passed. Inspected WPF captures of My Agents, the organizer, approval, report and undo in light and narrow dark layouts.
- Tests used isolated temporary files and controlled providers. The desktop test passed selections to the view model and exercised the actual approval buttons. Native picker interaction, live providers, installation and physical accessibility checks were outside this run. Undo covers the latest batch in memory. An interruption can leave a partial batch or empty category folders.

~~~powershell
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase14/baseline -v:q
dotnet test NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase14/baseline --no-build --logger trx --results-directory artifacts/phase14/before
dotnet test tests/NervOS.IntegrationTests -c Release --filter FullyQualifiedName~OrganizerTests --no-restore -v:minimal
dotnet restore NervOS.Desktop.slnx
dotnet format NervOS.Desktop.slnx --no-restore
dotnet build NervOS.Desktop.slnx -c Release --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release --no-build --logger trx --results-directory artifacts/phase14/after
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
git diff --check
~~~

## Phase 13 local tools

2026-12-20 · Local work over the uncommitted Phase 12 engine. [Decision 0009](decisions/0009-tools.md) records the closed registry, session permissions, one pending request and transient output. The agent detail view opens Tools and permissions. Activity hosts the Approval Center.

- The baseline Release build and all 115 tests passed. Six new [tool tests](testing.md#phase-13-tool-checks) passed. The first render showed a record representation in the picker. Corrected its label and an analyzer warning before final verification.
- The final Release build had zero warnings and errors. All 7 unit and 114 integration tests passed with no skips. Formatting verification and git diff whitespace checks passed. Inspected the light and narrow dark WPF captures for permissions, pending approval and completed output.
- Verification used isolated data and fake providers. No live provider, physical accessibility, packaging or installer qualification. This phase adds no file mutation, automatic tool dispatch, persistent permissions or schema change.

## Phase 12 engine foundation

2026-12-20 · Windows 11 x64 build 26300, SDK 11.0.101 · local changes over a5d844c. Release NervOS.Application.dll SHA-256 `0EC3DFB557C42946DD47E83201744ED8FA43F32537AA1CCF0DFE40DE1AB22DBE`.

[Decision 0008](decisions/0008-engine.md) records the new application interface, three managers, shared native host, Core policy and lifecycle event delivery. The Phase 10 shell uses this engine. Existing single-process, one-worker, four-task capacity, transient input, local-only and single-submission constraints remain. Waiting document work now rechecks the profile's document permission at dispatch. Late discovery and credential checks cannot grant access after suspension or stop.

- **Baseline.** Release build passed. Four unit and 101 integration tests passed. One Windows automation test failed during shutdown with Unsupported Pattern selecting Settings. It passed on a focused rerun of the unchanged baseline. The test helper now finds navigation tabs by control type and name before using the selection pattern.
- **Development.** Corrected a task return type and old member references caught by initial builds. All 52 focused writing, queue, local model and navigation checks then passed.
- **Verification.** Release build passed with zero errors and warnings. All 7 unit and 108 integration cases passed with no skips. Formatting verification and whitespace checks passed. [Engine checks](testing.md#phase-12-engine-checks) include nine new cases covering policy, cross-engine consent, ordered metadata events, observer failure, document permission, immutable input and late checks. A final focused repeat passed 3 unit and 19 integration cases, including the previously intermittent Settings navigation check.
- **Scope.** Isolated temporary profiles, synthetic inputs and controlled providers. No new schema, dependency, external service, installer or version change. This source verification does not qualify Phase 11, live T10, packaging or distribution. Tool execution, scheduling and third-party agents remain outside this phase.

~~~powershell
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path artifacts/phase12/baseline -v:q
dotnet test NervOS.Desktop.slnx -c Release --no-build --artifacts-path artifacts/phase12/baseline --logger trx --results-directory artifacts/phase12/before
dotnet restore NervOS.Desktop.slnx
dotnet format NervOS.Desktop.slnx --no-restore
dotnet build NervOS.Desktop.slnx -c Release --no-restore -v:q
dotnet test NervOS.Desktop.slnx -c Release --no-build --logger trx --results-directory artifacts/phase12/after
dotnet format NervOS.Desktop.slnx --verify-no-changes --no-restore
dotnet test NervOS.Desktop.slnx -c Release --no-build --filter "FullyQualifiedName~EngineTests|FullyQualifiedName~ExecutionPolicyTests|FullyQualifiedName~QueueTests|FullyQualifiedName~AgentControlsAndPersistedLocalOnlyBlockCloudButtons" --logger trx --results-directory artifacts/phase12/recheck
git diff --check
~~~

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
