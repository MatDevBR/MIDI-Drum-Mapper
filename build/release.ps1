# Builds the release packages into artifacts\: the installer, the portable ZIP, SHA256SUMS.txt and its signature.
# The app updates itself only to a release that has all four files (docs\RELEASING.md).
# Both packages carry the same MidiDrumMapper.exe (self-contained, single file, win-x64).
# Needs the .NET 8 SDK and Inno Setup 7 (winget install --id JRSoftware.InnoSetup.7 -e).
# Usage: powershell -ExecutionPolicy Bypass -File build\release.ps1   (Windows PowerShell 5.1 or PowerShell 7)
param([string]$KeyFile = "$env:USERPROFILE\.midi-drum-mapper\update-signing-key.txt") # build\new-signing-key.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $root 'src\MidiDrumMapper'
$out = Join-Path $root 'artifacts'

function Invoke-Checked([string]$exe, [string[]]$arguments) {
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$exe failed with exit code $LASTEXITCODE" }
}

# The version is set once, in MidiDrumMapper.csproj.
$version = "$(& dotnet msbuild $app -getProperty:Version)".Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Unexpected version '$version' in MidiDrumMapper.csproj" }
$name = "MIDI-Drum-Mapper-$version"

$iscc = @((Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source,
          "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe",
          "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
          "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe") | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 7 not found: winget install --id JRSoftware.InnoSetup.7 -e' }

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
# Without this, MidiDrumMapper.Core.dll carries the path of this folder. Clean first: a dll built earlier would be used as it is.
$env:DebugType = 'none'
Invoke-Checked dotnet @('clean', (Join-Path $root 'MidiDrumMapper.sln'), '-c', 'Release', '-v', 'quiet')
Invoke-Checked dotnet @('test', (Join-Path $root 'MidiDrumMapper.sln'), '-c', 'Release')

$publish = Join-Path $out 'publish'
Invoke-Checked dotnet @('publish', $app, '-p:PublishProfile=win-x64', "-p:PublishDir=$publish\")
$exe = Join-Path $publish 'MidiDrumMapper.exe'
$fileVersion = (Get-Item $exe).VersionInfo.FileVersion
if ($fileVersion -ne "$version.0") { throw "MidiDrumMapper.exe has version $fileVersion, expected $version.0" }

# What only build\update-test.ps1 may build (updates from a local server) must not be here. The single-file exe is compressed: look in the dll it was made from.
$dll = [System.Text.Encoding]::GetEncoding(28591).GetString([System.IO.File]::ReadAllBytes((Join-Path $app 'obj\Release\net8.0-windows\win-x64\MidiDrumMapper.dll')))
if ($dll.Contains("M`0D`0M`0_`0T`0E`0S`0T`0")) { throw 'This is a test build of the updater.' }
$core = [System.IO.File]::ReadAllBytes((Join-Path $root 'src\MidiDrumMapper.Core\obj\Release\net8.0\MidiDrumMapper.Core.dll'))
if ([System.Text.Encoding]::ASCII.GetString($core).Contains('.pdb')) { throw 'MidiDrumMapper.Core.dll carries the path of this folder.' }
$publicKey = [regex]::Match((Get-Content (Join-Path $app 'Updater.cs') -Raw), 'PublicKey = "([^"]+)"').Groups[1].Value
if (-not $publicKey -or -not $dll.Contains(($publicKey.ToCharArray() -join "`0"))) { throw 'The app has no public key for updates: build\new-signing-key.ps1' }

# Portable: one folder, extracted and run as is; portable.txt keeps the user's files in Data\ next to the exe.
$stage = Join-Path $out 'portable\MIDI Drum Mapper'
New-Item -ItemType Directory $stage | Out-Null
Copy-Item $exe, (Join-Path $root 'installer\portable.txt'), (Join-Path $root 'installer\THIRD-PARTY-NOTICES.txt') $stage
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $stage 'LICENSE.txt')
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
# Entries one by one: Windows PowerShell's CreateFromDirectory writes "\" in entry names, which other unzip tools mishandle.
$zip = [System.IO.Compression.ZipFile]::Open((Join-Path $out "$name-portable-win-x64.zip"), 'Create')
try {
    foreach ($f in Get-ChildItem $stage -File) {
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $f.FullName, "MIDI Drum Mapper/$($f.Name)", 'Optimal')
    }
} finally { $zip.Dispose() }

Invoke-Checked $iscc @('/Q', "/DAppVersion=$version", "/DPublishDir=$publish", "/DOutputDir=$out", (Join-Path $root 'installer\MidiDrumMapper.iss'))

Remove-Item $publish, (Join-Path $out 'portable') -Recurse -Force
$sums = Get-ChildItem $out -File | Sort-Object Name | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)" }
# LF, not CRLF: "sha256sum -c" takes the CR as part of the file name.
$list = Join-Path $out 'SHA256SUMS.txt'
[System.IO.File]::WriteAllText($list, ($sums -join "`n") + "`n")
if (Test-Path $KeyFile) { & (Join-Path $PSScriptRoot 'sign.ps1') -File $list -KeyFile $KeyFile -PublicKey $publicKey }
else { Write-Warning "No signing key at $KeyFile. Installed copies will ignore these packages: they can't be published as an update." }
Get-ChildItem $out | Format-Table Name, Length -AutoSize
