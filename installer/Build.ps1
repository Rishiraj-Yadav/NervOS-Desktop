# Build only an unsigned internal installer. Never reuse a previous publish tree.
[CmdletBinding()]
param([string]$Compiler = "$PSScriptRoot\..\artifacts\inno\tools\ISCC.exe")
$ErrorActionPreference = 'Stop'
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path
if ((Get-AuthenticodeSignature $Compiler).Status -ne 'Valid' -or (& $Compiler --version) -ne '7.1.1') {
    throw 'Expected a signed Inno Setup 7.1.1 compiler.'
}
$root = (Resolve-Path "$PSScriptRoot\..").Path
$out = Join-Path $root "artifacts\phase8\$([guid]::NewGuid().ToString('N'))"
$payload = Join-Path $out 'publish'
$notices = Join-Path $payload 'Notices'
$null = New-Item -ItemType Directory -Path $notices
dotnet publish "$root\src\NervOS.Desktop" -c Release -r win-x64 --self-contained true -o $payload `
    -p:PublishTrimmed=false -p:PublishSingleFile=false -p:DebugType=None -p:RuntimeFrameworkVersion=10.0.16
if ($LASTEXITCODE) { throw 'Self-contained publish failed.' }
$version = (Get-Item "$payload\NervOS.exe").VersionInfo.ProductVersion
if ($version -ne '0.1.0-rc.2') { throw 'Unexpected application version.' }
foreach ($file in 'coreclr.dll','hostfxr.dll','PresentationFramework.dll','e_sqlite3.dll','NervOS.dll') {
    if (!(Test-Path "$payload\$file" -PathType Leaf)) { throw "Missing $file" }
}
$assets = Get-Content "$root\src\NervOS.Desktop\obj\project.assets.json" -Raw | ConvertFrom-Json
$runtime = $assets.packageFolders.PSObject.Properties.Name |
    ForEach-Object { Join-Path $_ 'microsoft.netcore.app.runtime.win-x64\10.0.16' } |
    Where-Object { Test-Path $_ } | Select-Object -First 1
Copy-Item "$runtime\LICENSE.TXT","$runtime\THIRD-PARTY-NOTICES.TXT","$PSScriptRoot\notices\*.txt" $notices
Copy-Item (Join-Path (Split-Path $Compiler) 'license.txt') "$notices\Inno-Setup.txt"
$files = Get-ChildItem $payload -File -Recurse -Force
if ($files | Where-Object { $_.Name -match '\.(db(-wal|-shm|-journal)?|bin|sqlite3?|log|pdb|pfx|pem|key)$|^\.env|Tests?\.dll$' }) {
    throw 'Unexpected files in publish tree.'
}
$files | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash $_.FullName).Hash,$_.FullName.Substring($payload.Length + 1)
} | Set-Content "$out\manifest.txt" -Encoding UTF8
& $Compiler --quiet --no-signing --no-ide-signtools "--output-dir=$out" "--define=Payload=$payload" "$PSScriptRoot\NervOS.iss"
if ($LASTEXITCODE) { throw 'Installer compilation failed.' }
$setup = Get-Item "$out\NervOS-Setup.exe"
if ($setup.VersionInfo.ProductVersion.Trim() -ne $version -or
    $setup.VersionInfo.FileVersion.Trim() -ne '0.1.0.2' -or
    $setup.VersionInfo.CompanyName.Trim() -ne 'NervOS' -or
    (Get-AuthenticodeSignature $setup.FullName).Status -ne 'NotSigned') {
    throw 'Unexpected installer identity.'
}
$setup.FullName
(Get-FileHash $setup.FullName).Hash
