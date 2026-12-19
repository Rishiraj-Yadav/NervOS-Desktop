# Desktop development

Open this repository as a separate Visual Studio and Codex workspace. Confirm the root with `git rev-parse --show-toplevel`. The planned application needs no web server, database service, Docker, Node, Python or WSL.

Phase 0 verified Visual Studio Community 2026 with .NET desktop development, SDK 11.0.101, Windows Desktop runtime 10.0.16 and a temporary WPF build targeting .NET 10. Check future machines with `dotnet --list-sdks`, `dotnet --list-runtimes` and `dotnet new list wpf`. Keep the target framework separate from the installed SDK version.

## Phase 3 scope

1. Review Git status. Create the solution and four projects in [layout](layout.md). Use modern WPF and a WinExe host named NervOS.exe. Make an empty window launchable.
2. Add UnitTests and IntegrationTests with xUnit. Wire only [allowed references](architecture.md). Add structural tests for forbidden project dependencies and an integration smoke check for composition.
3. Enable nullable analysis and consistent formatting. Centralize package versions. Record the actual SDK and restore strategy. Defer provider SDKs, migration tooling and installer packages to their milestones.
4. Build Release, run both test projects, open the shell on Windows, verify shutdown and update [status](status.md). No real provider calls or schema creation during scaffolding.

## Build and test

~~~powershell
dotnet restore .\NervOS.Desktop.slnx
dotnet build .\NervOS.Desktop.slnx -c Release --no-restore
dotnet test .\NervOS.Desktop.slnx -c Release --no-build
dotnet format .\NervOS.Desktop.slnx --verify-no-changes --no-restore
$env:NERVOS_TEST_ID = [guid]::NewGuid().ToString("N")
try { dotnet run --project .\src\NervOS.Desktop -c Release --no-build }
finally { Remove-Item Env:NERVOS_TEST_ID }
~~~

Run from the repository root in an interactive Windows session. Integration tests use unique temporary profiles and open real windows. The final command starts a separate temporary profile for manual checks. Reuse the same GUID for repeat launches. In this mode document imports and exports must stay under `%TEMP%\NervOS-<GUID without hyphens>`. Sign-in shortcut tests use the Startup subfolder of that temporary profile. Pass synthetic file drops directly to the view model in automated tests. Without the override the app uses the current Windows user's local data. Use Quit NervOS in Settings or the tray menu to exit. Closing the window hides it by default. See [status](status.md) for results.

For each change read the milestone and status, state an observable goal, add a focused regression check and verify the affected behavior. Update relevant decisions, UX or data contracts. Keep generated files, credentials and user content outside version control.

## Phase 5 integrated verification

Use a fresh output directory for each candidate run. The following commands build and test the same framework-dependent application. The Windows tests need an interactive desktop. They exercise WPF and the tray using temporary profiles, synthetic input and controlled providers. The detailed test log records the automated lecture journey timing.

~~~powershell
$out = Join-Path 'artifacts' ('phase5-' + [guid]::NewGuid().ToString('N'))
dotnet build NervOS.Desktop.slnx -c Release --artifacts-path $out
if ($LASTEXITCODE) { throw 'Candidate build failed' }
dotnet test NervOS.Desktop.slnx -c Release --no-build --artifacts-path $out --logger 'console;verbosity=detailed' --logger trx --results-directory (Join-Path $out 'evidence')
~~~

[Accessibility tests](../tests/NervOS.IntegrationTests/CandidateAccessibilityTests.cs) render the WPF visual tree at 96, 144 and 192 DPI using normal and high-contrast resource selection. [Journey tests](../tests/NervOS.IntegrationTests/CandidateJourneyTests.cs) exercise the [five walkthroughs](ux.md) and retention boundaries. The test harness controls the response time. Assess first-time usability and real provider latency separately. See [status](status.md) for the tested build and remaining gates.
