# Builds the release packages into artifacts\: the installer, the portable ZIP and SHA256SUMS.txt.
# Both packages carry the same MidiDrumMapper.exe (self-contained, single file, win-x64).
# Needs the .NET 8 SDK and Inno Setup 7 (winget install --id JRSoftware.InnoSetup.7 -e).
# Usage: powershell -ExecutionPolicy Bypass -File build\release.ps1   (Windows PowerShell 5.1 or PowerShell 7)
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
Invoke-Checked dotnet @('test', (Join-Path $root 'MidiDrumMapper.sln'), '-c', 'Release')

$publish = Join-Path $out 'publish'
Invoke-Checked dotnet @('publish', $app, '-p:PublishProfile=win-x64', "-p:PublishDir=$publish\")
$exe = Join-Path $publish 'MidiDrumMapper.exe'
$fileVersion = (Get-Item $exe).VersionInfo.FileVersion
if ($fileVersion -ne "$version.0") { throw "MidiDrumMapper.exe has version $fileVersion, expected $version.0" }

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
[System.IO.File]::WriteAllText((Join-Path $out 'SHA256SUMS.txt'), ($sums -join "`n") + "`n")
Get-ChildItem $out | Format-Table Name, Length -AutoSize
