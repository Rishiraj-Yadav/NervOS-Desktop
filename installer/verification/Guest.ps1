# Isolated, destructive test. Use a separate offline Windows 11 VM for each case.
# Run only as the fresh non-admin Tester account from the lab DVD.
param([Parameter(Mandatory)][ValidateSet('keep','remove')][string]$Case,
      [switch]$History,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$Sha256)
$ErrorActionPreference = 'Stop'
if ($env:COMPUTERNAME -ne "NERVOS-$Case" -or $env:USERNAME -ne 'Tester' -or
    [IO.DriveInfo]::new($PSScriptRoot).DriveType -ne 'CDRom') { throw 'Disposable lab only' }

$port = [IO.Ports.SerialPort]::new('COM1',115200)
$port.WriteTimeout = 5000
$port.Open()
function Report($message) {
    $port.WriteLine([DateTime]::UtcNow.ToString('s') + 'Z ' + $message)
}
function Check([bool]$condition,$name) {
    if (!$condition) { Report "FAIL $name"; throw 'Assertion' }
    Report "PASS $name"
}
function Wait-Check([scriptblock]$condition) {
    for ($i=0; $i -lt 150; $i++) {
        if (& $condition) { return }
        Start-Sleep -Milliseconds 400
    }
    throw 'Timeout'
}
function Install($file,$extra='',[switch]$Blocked) {
    $child = Start-Process $file -ArgumentList "/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART $extra" -PassThru
    if (!$child.WaitForExit(300000)) { throw 'Installer timeout' }
    Report "Setup exit $($child.ExitCode)"
    if ($Blocked) { Check ($child.ExitCode -ne 0) 'Refused while running' }
    else { Check ($child.ExitCode -eq 0) 'Setup success' }
}
function Find-Label($label,$parent=$window) {
    $criterion = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$label)
    $parent.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$criterion)
}
function Find-Top($name) {
    $criterion = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$name)
    $screen.FindFirst([System.Windows.Automation.TreeScope]::Children,$criterion)
}
function Click-Label($label,$parent=$window) {
    Wait-Check { ($item = Find-Label $label $parent) -and $item.Current.IsEnabled }
    (Find-Label $label $parent).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Select-Page($label) {
    (Find-Label $label).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 400
}
function Open-App {
    Start-Process $link
    Wait-Check { Find-Top 'NervOS' }
    $script:window = Find-Top 'NervOS'
    $script:app = Get-Process -Id $window.Current.ProcessId
    $null = $app.Handle
    Wait-Check { Find-Label 'Settings' }
    Check ($app.Path -eq "$bin\NervOS.exe") 'Start link opened installed application'
}
function Quit-App {
    Select-Page 'Settings'
    Click-Label 'Quit NervOS'
    Check ($app.WaitForExit(30000) -and $app.ExitCode -eq 0) 'Quit cleanly'
}
function Check-Result($label='Saved rewrite',$expected='Synthetic retained result') {
    $name = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$label)
    $edit = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)
    $filter = [System.Windows.Automation.AndCondition]::new($name,$edit)
    $tree = [System.Windows.Automation.TreeScope]::Descendants
    Wait-Check { $window.FindFirst($tree,$filter) }
    $value = $window.FindFirst($tree,$filter).GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    Check ($value.Current.Value.Trim() -eq $expected) 'Expected saved content'
}
function Find-Notice {
    $handle = [LabDialogs]::FindWindow([IntPtr]::Zero,'NervOS notification')
    if ($handle -ne [IntPtr]::Zero -and [LabDialogs]::IsWindowVisible($handle)) {
        $banner = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
        if (Find-Label $label $banner) { $banner }
    }
}
function Test-RefinedUI {
    Check ((Get-Item "$bin\NervOS.exe").VersionInfo.ProductVersion -eq '0.1.0-rc.2') 'Installed RC2 application version'
    Check ((Find-Label 'Connect cloud model') -and (Find-Label 'Set up Ollama')) 'Home model setup choices'
    Select-Page 'Settings'
    Check ((Find-Label 'About NervOS') -and (Find-Label 'Local storage') -and (Find-Label 'Manage history')) 'About and storage management'
    Select-Page 'My Agents'
    Check ((Find-Label 'Customize a copy') -and (Find-Label 'Make the rewrite more concise')) 'Assistant customization and concise output'
    Select-Page 'Home'
}
function Test-Task {
    $script:stage = 'loopback fixture'
    $script:job = Start-Job -FilePath (Join-Path $PSScriptRoot 'LocalFixture.ps1')
    Wait-Check { (Receive-Job $job -Keep) -eq 'ready' }
    Select-Page 'Settings'
    Click-Label 'Enable local-only mode'
    Wait-Check { Find-Label 'Allow cloud connections' }
    Click-Label 'Check Ollama'
    Wait-Check { Find-Label "Available in My Agents $([char]183) lab:1b" }
    Report 'PASS local-only fake discovery'
    $script:stage = 'select synthetic model'
    Select-Page 'My Agents'
    $combo = Find-Label 'Writing model'
    $expand = $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    $expand.Expand()
    $kind = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::ListItem)
    Wait-Check { $combo.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$kind) }
    $items = $combo.FindAll([System.Windows.Automation.TreeScope]::Descendants,$kind)
    Check ($items.Count -eq 1) 'One local model'
    $items[0].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $expand.Collapse()
    $script:stage = 'review'
    (Find-Label 'Paragraph').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('Synthetic packaging check.')
    Click-Label 'Review request'
    $approval = 'I approve sending this request once'
    Wait-Check { Find-Label $approval }
    (Find-Label $approval).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    Click-Label 'Run once'
    $script:stage = 'installed notification'
    Start-Sleep -Milliseconds 700
    $null = $app.CloseMainWindow()
    Wait-Check { !(Find-Top 'NervOS') }
    $label = "NervOS $([char]183) Result saved. Open result"
    Wait-Check { $job.State -ne 'Running' -or (Find-Notice) }
    Report "Local fixture state $($job.State)"
    if ($job.State -eq 'Failed') {
        Report "Fixture failure $($job.ChildJobs[0].JobStateInfo.Reason.GetType().Name)"
        throw 'Local fixture failed'
    }
    Wait-Check { Find-Notice }
    Report 'PASS notification shown'
    Click-Label $label (Find-Notice)
    Wait-Check { Find-Top 'NervOS' }
    Check-Result
    Check ((Wait-Job $job -Timeout 10).State -eq 'Completed') 'One synthetic chat completed and notification opened its result'
}

function Get-Prompts {
    $handle = [IntPtr]::Zero
    while (($handle = [LabDialogs]::FindWindowEx([IntPtr]::Zero,$handle,'#32770',[IntPtr]::Zero)) -ne [IntPtr]::Zero) {
        if (![LabDialogs]::IsWindowVisible($handle)) { continue }
        $prompt = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
        if ($prompt.Current.Name -match 'NervOS|^Setup$|^Exit Setup$|^Uninstall$') { $prompt }
    }
}
function Get-Dialogs {
    $screen.FindAll([System.Windows.Automation.TreeScope]::Children,[System.Windows.Automation.Condition]::TrueCondition) |
        Where-Object { $_.Current.Name -match 'NervOS|^Setup$|^Exit Setup$|^Uninstall$' }
}
function Find-Button($dialog,$id) {
    $button = [LabDialogs]::GetDlgItem([IntPtr]$dialog.Current.NativeWindowHandle,$id)
    if ($button -ne [IntPtr]::Zero) { [System.Windows.Automation.AutomationElement]::FromHandle($button) }
}
function Push-Button($button) {
    $hwnd = [IntPtr]$button.Current.NativeWindowHandle
    if ($hwnd -eq [IntPtr]::Zero -or ![LabDialogs]::PostMessage($hwnd,245,0,0)) { throw 'Dialog button unavailable' }
    Start-Sleep -Milliseconds 800
}
function Test-Cancel {
    $child = Start-Process $setup -ArgumentList '/SP- /NORESTART' -PassThru
    Wait-Check { Get-Dialogs | Where-Object { $_.Current.ClassName -like '*WizardForm*' } }
    $wizard = Get-Dialogs | Where-Object { $_.Current.ClassName -like '*WizardForm*' } | Select-Object -First 1
    $wizard.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    for ($i=0; $i -lt 30 -and !$child.HasExited; $i++) {
        Start-Sleep -Milliseconds 600
        foreach ($dialog in Get-Prompts) {
            if ($dialog.Current.ClassName -eq '#32770' -and ($yes = Find-Button $dialog 6)) { Push-Button $yes }
        }
    }
    Report "Wizard exited $($child.HasExited) code $($child.ExitCode)"
    Check ($child.HasExited -and $child.ExitCode -eq 2 -and !(Test-Path $registration) -and
        !(Test-Path "$bin\NervOS.exe") -and !(Test-Path $link)) 'Wizard cancelled before install'
}
function Test-Uninstall {
    $child = Start-Process "$bin\unins000.exe" -ArgumentList '/NORESTART' -PassThru
    $confirmed = $false
    $choice = $false
    $noticed = $false
    for ($i=0; $i -lt 180; $i++) {
        if ($child.HasExited -and !$noticed) {
            Report "Uninstaller launcher exit $($child.ExitCode)"
            $noticed = $true
        }
        if ($choice -and $child.HasExited -and !(Test-Path $bin) -and !(Get-Prompts)) { break }
        Start-Sleep -Milliseconds 500
        foreach ($dialog in Get-Prompts) {
            if ($dialog.Current.ClassName -ne '#32770') { continue }
            $labels = $dialog.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition) |
                ForEach-Object { $_.Current.Name }
            if ($labels -like '*permanently remove NervOS data*') {
                Check ($confirmed -and !$choice) 'Separate data-removal prompt'
                $no = Find-Button $dialog 7
                $default = [LabDialogs]::SendMessage([IntPtr]$dialog.Current.NativeWindowHandle,1024,0,0)
                Check (($default.ToInt64() -band 65535) -eq 7 -or $no.Current.HasKeyboardFocus) 'Keep data is default'
                if ($Case -eq 'remove') { Push-Button (Find-Button $dialog 6) }
                else { Push-Button $no }
                $choice = $true
            } elseif (!$confirmed -and ($labels -like '*remove NervOS*' -or $labels -like '*uninstall NervOS*')) {
                Push-Button (Find-Button $dialog 6)
                $confirmed = $true
                Report 'PASS main uninstall confirmation'
            } elseif ($labels -like '*successfully removed*') {
                Check ([LabDialogs]::PostMessage([IntPtr]$dialog.Current.NativeWindowHandle,16,0,0)) 'Dismissed uninstall success'
                Start-Sleep -Milliseconds 800
            } elseif ($labels -like '*could not be removed*') {
                throw 'Uninstall reported incomplete removal'
            }
        }
    }
    Check ($choice -and $child.HasExited -and $child.ExitCode -eq 0) "Interactive uninstall $Case"
}
try {
    $stage = 'preflight'
    Report "BEGIN $Case"
    $os = Get-CimInstance Win32_OperatingSystem
    Report "Guest $($os.Caption) $($os.Version) $($os.OSArchitecture)"
    Check ([Environment]::Is64BitOperatingSystem -and $env:PROCESSOR_ARCHITECTURE -eq 'AMD64' -and
        [int]$os.BuildNumber -ge 22000 -and $os.Caption -like '*Windows 11*') 'Windows 11 x64'
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    Check (!(($identity.Groups | ForEach-Object Value) -contains 'S-1-5-32-544')) 'Standard account'
    Check (@(Get-NetAdapter -ErrorAction SilentlyContinue | Where-Object Status -eq 'Up').Count -eq 0) 'Offline'
    Check (!(Get-Command dotnet -ErrorAction SilentlyContinue) -and !(Test-Path "$env:ProgramFiles\dotnet\shared") -and
        !(Test-Path "$env:ProgramFiles\dotnet\sdk") -and !(Test-Path "$env:ProgramFiles\Microsoft Visual Studio")) 'No shared runtime, SDK or Visual Studio'
    $setup = Join-Path $PSScriptRoot 'NervOS-Setup.exe'
    $m1 = Join-Path $PSScriptRoot 'M1.exe'
    Check ((Get-FileHash $setup).Hash -eq $Sha256) "Installer SHA256 $Sha256"
    Check ((Get-FileHash $m1).Hash -eq '27DB125BB119C51AB8E07D11F449DD50496CBD023A234E502279995036714ABE') 'M1 installer retained'
    $info = (Get-Item $setup).VersionInfo
    Check ($info.CompanyName.Trim() -eq 'NervOS' -and $info.ProductVersion.Trim() -eq '0.1.0-rc.2' -and
        $info.FileVersion.Trim() -eq '0.1.0.2' -and (Get-AuthenticodeSignature $setup).Status -eq 'NotSigned') 'Internal unsigned NervOS RC identity'
    $bin = "$env:LOCALAPPDATA\Programs\NervOS"
    $data = "$env:LOCALAPPDATA\NervOS"
    $db = "$data\Data\nervos.db"
    $backup = "$data\Backups\pre-upgrade.db"
    $link = Join-Path ([Environment]::GetFolderPath('Programs')) 'NervOS.lnk'
    $desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'NervOS.lnk'
    $startup = Join-Path ([Environment]::GetFolderPath('Startup')) 'NervOS.lnk'
    $current = Join-Path ([Environment]::GetFolderPath('Startup')) 'NervOS Desktop.lnk'
    $registration = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{3626237D-638F-45BB-9FB4-2183F3D4C3BB}_is1'
    Check (!(Test-Path $data) -and !(Test-Path $bin) -and !(Test-Path $link) -and !(Test-Path $registration) -and
        !(Test-Path $desktop) -and !(Test-Path $startup) -and !(Test-Path $current)) 'Clean profile'
    Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
    Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class LabDialogs {
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, IntPtr title);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]
    public static extern IntPtr GetDlgItem(IntPtr h, int id);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    public static extern IntPtr FindWindow(IntPtr cls, string title);
    [DllImport("user32.dll")]
    public static extern bool PostMessage(IntPtr h, int message, int wParam, int lParam);
    [DllImport("user32.dll")]
    public static extern IntPtr SendMessage(IntPtr h, int message, int wParam, int lParam);
}
"@
    $screen = [System.Windows.Automation.AutomationElement]::RootElement
    $stage = 'cancel'
    Test-Cancel
    if ($Case -eq 'remove') {
        $stage = 'M1'
        Install $m1 '/TASKS="startup,desktopicon"'
        Check ((Test-Path $startup) -and (Test-Path $desktop)) 'M1 opt-in shortcuts'
        Open-App
        Select-Page 'Settings'
        Click-Label 'Use dark theme'
        Wait-Check { (Find-Label 'Saved on this PC') -and (Find-Label 'Use light theme') }
        $old = (Get-FileHash "$bin\NervOS.exe").Hash
        Install $setup -Blocked
        Check (!$app.HasExited -and (Get-FileHash "$bin\NervOS.exe").Hash -eq $old) 'Running M1 protected'
        $null = $app.CloseMainWindow()
        Check ($app.WaitForExit(30000) -and $app.ExitCode -eq 0) 'Clean M1 exit'
        if ($History) {
            # Optional separate run. Never launch the older binary with this later fixture.
            $stage = 'seed M4'
            Copy-Item $db (Join-Path $env:TEMP 'M1-original.db')
            Copy-Item (Join-Path $PSScriptRoot 'M4.db') $db
            (Get-Item $db).IsReadOnly = $false
            Report 'Seeded M4 schema and synthetic document history'
        }
        $prior = (Get-FileHash $db).Hash
    }
    $stage = 'install'
    Install $setup
    $entry = Get-ItemProperty $registration
    Check ($entry.Publisher -eq 'NervOS' -and $entry.DisplayVersion -eq '0.1.0-rc.2' -and (Test-Path $link)) 'Per-user registration and Start link'
    foreach ($file in 'NervOS.exe','coreclr.dll','hostfxr.dll','PresentationFramework.dll','e_sqlite3.dll','Notices\Components.txt') {
        Check (Test-Path "$bin\$file") "Installed $file"
    }
    if ($Case -eq 'remove') {
        $stage = 'blocked migration'
        Check (Test-Path $desktop) 'Preserved desktop shortcut'
        Check (!(Test-Path $startup)) 'Retired M1 shortcut'
        Check (Test-Path $current) 'M1 sign-in shortcut migrated'
        Check ((Get-FileHash $db).Hash -eq $prior) 'Setup left pre-upgrade database unchanged'
        $blocker = New-Item -ItemType File "$data\Backups"
        $failed = Start-Process "$bin\NervOS.exe" -PassThru
        Wait-Check { Find-Top 'NervOS startup stopped' }
        $warning = Find-Top 'NervOS startup stopped'
        Check ([LabDialogs]::PostMessage([IntPtr]$warning.Current.NativeWindowHandle,16,0,0)) 'Closed startup warning'
        Check ($failed.WaitForExit(30000) -and $failed.ExitCode -eq 1 -and (Get-FileHash $db).Hash -eq $prior) 'Failed backup stopped migration without changing prior database'
        Remove-Item -LiteralPath $blocker.FullName
    } else {
        Check (!(Test-Path $desktop) -and !(Test-Path $startup) -and !(Test-Path $current)) 'Optional shortcuts off by default'
    }
    $stage = 'offline launch'
    Open-App
    Test-RefinedUI
    Click-Label 'Try a sample'
    Wait-Check { (Find-Label 'Close sample') -and (Find-Label 'What forms cloud droplets?') }
    Click-Label 'Close sample'
    Report 'PASS offline sample'
    if ($History) {
        $stage = 'migrated history'
        Click-Label 'Latest result'
        Check-Result 'Saved result' 'Synthetic notes'
        Report 'PASS upgraded document history'
    }
    Select-Page 'Settings'
    if ($Case -eq 'remove') {
        Check ((Test-Path $backup) -and (Find-Label 'Use light theme') -and (Find-Label 'Disable start at sign-in')) 'Recovered upgrade retained dark theme, backup and startup preference'
    } else {
        Click-Label 'Use dark theme'
        Wait-Check { Find-Label 'Use light theme' }
        Click-Label 'Start at sign-in'
        Wait-Check { (Test-Path $current) -and (Find-Label 'Disable start at sign-in') }
    }
    $stage = 'tray'
    $original = $app.Id
    $null = $app.CloseMainWindow()
    Wait-Check { !(Find-Top 'NervOS') }
    Start-Sleep 2
    Open-App
    Start-Sleep 2
    Check ($app.Id -eq $original -and @(Get-Process NervOS).Count -eq 1) 'Second launch restored tray instance'
    Test-Task
    $stage = 'preserve history'
    Quit-App
    $snapshot = (Get-FileHash $db).Hash
    Install $setup
    Check ((Get-FileHash $db).Hash -eq $snapshot -and (Test-Path $current)) 'Reinstall preserved task database and sign-in'
    Open-App
    Click-Label 'Latest result'
    Check-Result
    Select-Page 'Settings'
    Check ((Find-Label 'Use light theme') -and (Find-Label 'Allow cloud connections')) 'Theme and local-only mode persisted'
    Quit-App
    $stage = 'prepare removal fixtures'
    $null = [IO.Directory]::CreateDirectory("$data\Credentials")
    $null = [IO.Directory]::CreateDirectory("$data\Backups")
    if ($Case -eq 'keep') { Copy-Item $db $backup }
    $temporary = "$data\Backups\$([guid]::NewGuid().ToString('N')).db"
    Copy-Item $backup $temporary
    $dummy = "$data\Credentials\$([guid]::NewGuid().ToString('N')).bin"
    $null = Add-Type -AssemblyName System.Security
    $bytes = [Security.Cryptography.ProtectedData]::Protect([byte[]](1,2,3),$null,'CurrentUser')
    [IO.File]::WriteAllBytes($dummy,$bytes)
    $export = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Synthetic.md'
    $nested = "$data\Data\Synthetic.txt"
    foreach ($file in $export,$nested) { Set-Content $file 'Synthetic export' -NoNewline }
    $state = @{}
    foreach ($file in $db,$backup,$temporary,$dummy) { $state[$file] = (Get-FileHash $file).Hash }
    $stage = 'uninstall'
    Test-Uninstall
    Wait-Check { !(Test-Path $bin) -and !(Test-Path $link) -and !(Test-Path $registration) }
    Check (!(Test-Path $desktop) -and !(Test-Path $startup) -and !(Test-Path $current) -and
        !(Get-Process NervOS -ErrorAction SilentlyContinue)) 'Binaries, registration, process and all shortcuts absent'
    foreach ($file in $state.Keys) {
        if ($Case -eq 'keep') { Check ((Get-FileHash $file).Hash -eq $state[$file]) 'Owned fixture retained unchanged' }
        else { Check (!(Test-Path $file)) 'Owned fixture removed' }
    }
    Check ((Get-Content $export -Raw) -eq 'Synthetic export' -and (Get-Content $nested -Raw) -eq 'Synthetic export') 'Exports untouched'
    if ($Case -eq 'keep') {
        $stage = 'retained profile reinstall'
        Install $setup
        Check (!(Test-Path $current)) 'Reinstall did not reactivate startup'
        Open-App
        Click-Label 'Latest result'
        Check-Result
        Quit-App
        $before = (Get-FileHash $db).Hash
        Install "$bin\unins000.exe"
        Wait-Check { !(Test-Path $registration) -and !(Test-Path $bin) }
        Check ((Get-FileHash $db).Hash -eq $before) 'Silent uninstall retained data'
    }
    if ($Case -eq 'remove') {
        # Start RC1 only after confirmed removal. Never open an RC2 database with RC1.
        $stage = 'previous candidate'
        $previous = Join-Path $PSScriptRoot 'RC1.exe'
        Check ((Get-FileHash $previous).Hash -eq 'DD6BEA2E00D0455E6E42FA4D60A283D0BFE45471DE1FC733F0359BA33925D9A7') 'Verified Phase 6 installer'
        Check (!(Test-Path "$data\Data\nervos.db*") -and !(Test-Path $backup)) 'No later database before RC1'
        Install $previous
        Check ((Get-ItemProperty $registration).DisplayVersion -eq '0.1.0-rc.1') 'Registered RC1'
        Open-App
        Test-Task
        Quit-App
        $stage = 'direct RC1 upgrade'
        $snapshot = (Get-FileHash $db).Hash
        Install $setup
        Check ((Get-ItemProperty $registration).DisplayVersion -eq '0.1.0-rc.2' -and
            (Get-FileHash $db).Hash -eq $snapshot) 'RC1 to RC2 preserved history and updated registration'
        Open-App
        Test-RefinedUI
        Click-Label 'Latest result'
        Check-Result
        Select-Page 'Settings'
        Check ([bool](Find-Label 'Allow cloud connections')) 'Local-only mode survived RC1 upgrade'
        Quit-App
        Install "$bin\unins000.exe"
        Wait-Check { !(Test-Path $registration) -and !(Test-Path $bin) }
        Report 'PASS direct RC1 upgrade and offline result'
    }
    Report "COMPLETE $Case"
} catch {
    if ($job) {
        $routes = @(Receive-Job $job -Keep -ErrorAction SilentlyContinue).Count
        Report "Fixture $($job.State) events $routes"
    }
    Report "FAIL $stage line $($_.InvocationInfo.ScriptLineNumber) $($_.Exception.GetType().Name)"
    foreach ($frame in ($_.ScriptStackTrace -split "\r?\n")) {
        if ($frame -match 'line (\d+)') { Report "Frame $($Matches[1])" }
    }
    foreach ($dialog in Get-Prompts) { Report "Dialog class $($dialog.Current.ClassName)" }
} finally {
    $port.Close()
    shutdown.exe /s /t 5
}
