# Windows distribution checklist

Produce NervOS-Setup.exe containing a self-contained win-x64 publish of NervOS.exe and its dependencies. Use the per-user Inno Setup installer. Verify installer tooling, redistribution terms, version and signing process before adopting it. One setup executable may contain multiple application files. No separate .NET installation is expected.

## Candidate preparation

1. Record the revision, dependency versions, SDK, architecture, candidate version and [test results](testing.md). Ensure no developer profile, sample credential or private fixture ships.
2. Build in a clean output directory. Publish the WPF entry point in Release for win-x64 with self-contained runtime and trimming disabled initially. Keep data outside binaries. Verify native SQLite and theme resources.
3. Keep installer identity stable across upgrades. Register Start entry, optional shortcut, opt-in startup, uninstall and notification activation consistently. Verify notification activation from the installed build.
4. Request clean shutdown before replacing files. Never forcibly discard live work. Preserve the database and run compatible migrations on next start. For a failed upgrade retain the previous installer and consistent backup. Never open a newer schema with an older binary.
5. Record publisher, signature verification, file version and SHA-256 of the final installer. Keep signing material outside the repository. Label unsigned builds for private testing only.

## Disposable Windows checks

Test a fresh standard user without SDK or Visual Studio. Cover install cancellation, first launch offline, repeat launch, normal tasks, close to tray, upgrade and uninstall. Confirm optionally retained user data and separately confirmed removal including backup copies and remembered credentials. Remove startup entries and shortcuts. Leave user exports alone.

Record T21–T24 and regressions. A release candidate needs a clear list of blockers and unverified cases. Signing, publishing and external distribution require their own authorization.

## Internal RC build

Use Windows x64 with the SDK and package versions in [status](status.md). Run the [Release regressions](development.md#phase-5-integrated-verification) first. Use the signed Inno Setup 7.1.1 compiler with its original tools directory and license. The local copy lives under ignored `artifacts/inno/tools`. From the repository root in PowerShell 7, run the following.

~~~powershell
./installer/Build.ps1
~~~

Pass `-Compiler` to specify another installation of the same compiler version. [Build.ps1](../installer/Build.ps1) creates a unique directory under `artifacts/phase8`, publishes win-x64 with .NET 10.0.16 and Windows Desktop, checks the payload and writes a separate SHA-256 manifest. [NervOS.iss](../installer/NervOS.iss) packages only that publish directory. Verify the printed installer path and hash against the file transferred to each test machine. Rebuilding creates another artifact, which needs its own verification.

This build explicitly disables signing and IDE signing tools. The publisher string is metadata. It does not authenticate the file. Preserve the original Inno Setup credits and website, the installed runtime notices, third-party attributions and license texts. See [Inno Setup licensing](https://jrsoftware.org/files/is/license.txt). For a separately authorized signed build, review redistribution terms again, keep signing keys outside the repository, sign and timestamp the application and uninstaller as well as setup, verify the signer and chain, and repeat artifact hashing and installed qualification. Never distribute this private candidate as a signed release.

## Upgrade and uninstall

Quit from Settings or the tray before setup or uninstall. Closing the window normally leaves the worker running. Setup checks the executable before replacement and [automatic closing](https://jrsoftware.org/inno-setup/documentation/topic_setup_closeapplications.htm) is disabled. Keep the earlier installer. A failed database upgrade must stop before work starts. Check storage and retry with the compatible build. Restore only after confirmation with the app stopped and a verified compatible database backup. Never point M1 at a migrated database.

The per-user Start menu link is always installed. Desktop and sign-in shortcuts are opt-in. Setup [selects existing tasks](https://jrsoftware.org/inno-setup/documentation/topic_isxfunc_wizardselecttasks.htm) from the installed links, including the legacy M1 sign-in shortcut. The running app handles notification activation. There is no background service.

Interactive uninstall asks separately whether to remove local data. **No** is the default. Silent uninstall keeps data. Choosing Yes removes the application database, SQLite sidecars, migration backup, temporary backup databases and remembered key blobs for that Windows user. It leaves exports and unrelated files in place. Review the [uninstall events](https://jrsoftware.org/inno-setup/documentation/topic_scriptevents.htm) before changing this sequence.

## Disposable test procedure

Use only authorized, disposable Windows 11 x64 guests. Never run the guest test on a development or personal profile. Provision separate disconnected machines named `NERVOS-KEEP` and `NERVOS-REMOVE`, each with a fresh standard user `Tester`, no developer tools and a COM1 serial file for redacted results. Reset to a clean disk between attempts. Keep all Windows provisioning media separate from the app.

Mount a test DVD containing [Guest.ps1](../installer/verification/Guest.ps1), [LocalFixture.ps1](../installer/verification/LocalFixture.ps1), the candidate as `NervOS-Setup.exe` and the original M1 installer as `M1.exe`. For the remove case, include the verified Phase 6 installer as `RC1.exe` (see the [Phase 6 evidence](status.md)). Run Windows PowerShell 5.1 in the interactive guest from that DVD. Supply the candidate SHA-256 from the build and the corresponding `-Case keep` or `-Case remove`. The harness verifies the environment and installer identities, drives the real wizard and WPF UI, performs uninstall and shuts down the disposable guest. Each loopback fixture accepts one synthetic generation. It supplies no evidence for live T10. Check the installed RC2 Home setup controls, About, storage actions and assistant customization. After the remove case verifies that no newer database remains, it installs RC1, creates a synthetic result, upgrades directly to RC2 and reopens that result offline. Keep the test DVD separate from the installer payload.

For an additional `-Case remove -History` run, add a synthetic `M4.db` on the DVD. Use `artifacts/tools/dotnet-ef migrations script 0 20261219081757_DocumentResults --project src/NervOS.Infrastructure --configuration Release --no-build` against a Release build. Apply the SQL to an empty SQLite database, set Preferences.Theme to Dark and insert the task and result in [M4UpgradeRetainsDocumentResultAndDefaultsToTray](../tests/NervOS.IntegrationTests/PreferencesTests.cs) with a timestamp earlier than the run. Check SQLite integrity and four applied migrations. The test closes M1 before staging the historical database and opens it only with the RC. Keep this run separate from the unmodified M1 upgrade.
