# Tries real updates from one test version to another, installed and portable, without publishing anything: the packages
# are built with the UPDATE_TEST constant (local server on 127.0.0.1, a throwaway key, another AppId) and live in
# artifacts\update-test with their own data. The installed app, Documents and the profiles in this repo aren't used.
# Test windows open and close by themselves for a few minutes. Output is off, so no key is ever sent.
# all-users and all-users-refused need your answers to Windows' permission request, so they run only when named.
# Usage: powershell -ExecutionPolicy Bypass -File build\update-test.ps1 [-SkipBuild] [-Only portable,installed,...] [-Work FOLDER]
param([switch]$SkipBuild, [string[]]$Only, [string]$Work) # Work: needs about 1.5 GB
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$work = if ($Work) { $Work } else { Join-Path $root 'artifacts\update-test' }
$feed = Join-Path $work 'feed'
$packages = Join-Path $work 'packages'
$trace = Join-Path $work 'trace.txt'
$port = 47115

function Invoke-Checked([string]$exe, [string[]]$arguments) {
    $output = & $exe @arguments
    if ($LASTEXITCODE -ne 0) { $output | Write-Host; throw "$exe failed with exit code $LASTEXITCODE" }
}

# ---------- packages: 0.2.0 to start from, 0.3.0 to move to, 0.4.0 that can't start ----------
if (-not $SkipBuild) {
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
    New-Item -ItemType Directory $packages | Out-Null
    & (Join-Path $PSScriptRoot 'new-signing-key.ps1') -KeyFile (Join-Path $work 'key.txt') | Select-Object -Last 1 | Set-Content (Join-Path $work 'public.txt') -Encoding ascii
    $iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe", "$env:ProgramFiles\Inno Setup 7\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) { throw 'Inno Setup 7 not found: winget install --id JRSoftware.InnoSetup.7 -e' }
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    foreach ($v in '0.2.0', '0.3.0', '0.4.0') {
        $kind = if ($v -eq '0.4.0') { 'broken' } else { 'yes' }
        $publish = Join-Path $work "build\$v\publish"
        Invoke-Checked dotnet @('publish', (Join-Path $root 'src\MidiDrumMapper'), '--artifacts-path', (Join-Path $work "build\$v"), '-p:PublishProfile=win-x64', "-p:PublishDir=$publish\", "-p:Version=$v", "-p:UpdateTest=$kind")
        $zip = [System.IO.Compression.ZipFile]::Open((Join-Path $packages "MIDI-Drum-Mapper-$v-portable-win-x64.zip"), 'Create')
        try {
            foreach ($f in @((Join-Path $publish 'MidiDrumMapper.exe'), (Join-Path $root 'installer\portable.txt'), (Join-Path $root 'installer\THIRD-PARTY-NOTICES.txt'))) {
                [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $f, "MIDI Drum Mapper/$(Split-Path $f -Leaf)", 'Fastest')
            }
        } finally { $zip.Dispose() }
        if ($v -ne '0.4.0') { Invoke-Checked $iscc @('/Q', '/DTest', "/DAppVersion=$v", "/DPublishDir=$publish", "/DOutputDir=$packages", (Join-Path $root 'installer\MidiDrumMapper.iss')) }
    }
    # 0.4.0's "installer" ends at once, like one whose permission was refused.
    Copy-Item "$env:SystemRoot\System32\where.exe" (Join-Path $packages 'MIDI-Drum-Mapper-0.4.0-setup-win-x64.exe')
    Remove-Item (Join-Path $work 'build') -Recurse -Force
}

# ---------- the pretended GitHub ----------
function Publish-Release([string]$version, [string]$damage) {
    if (Test-Path $feed) { Remove-Item $feed -Recurse -Force }
    $folder = New-Item -ItemType Directory (Join-Path $feed "download\v$version")
    Copy-Item (Join-Path $packages "MIDI-Drum-Mapper-$version-*") $folder
    $sums = Get-ChildItem $folder -File | Sort-Object Name | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)" }
    $list = Join-Path $folder 'SHA256SUMS.txt'
    [System.IO.File]::WriteAllText($list, ($sums -join "`n") + "`n")
    & (Join-Path $PSScriptRoot 'sign.ps1') -File $list -KeyFile (Join-Path $work 'key.txt') -PublicKey (Get-Content (Join-Path $work 'public.txt'))
    if ($damage -eq 'package') { # one byte, after the hashes were made
        foreach ($p in Get-ChildItem $folder -Filter 'MIDI-*') { $f = [System.IO.File]::OpenWrite($p.FullName); $f.Position = 1000; $f.WriteByte(1); $f.WriteByte(2); $f.Dispose() }
    }
    if ($damage -eq 'list') { [System.IO.File]::AppendAllText($list, "`n") }
    $assets = Get-ChildItem $folder -File | ForEach-Object { @{ name = $_.Name; state = 'uploaded'; size = $_.Length } }
    $release = @{ tag_name = "v$version"; draft = $false; prerelease = $false; body = "- Test version $version"; assets = @($assets) }
    [System.IO.File]::WriteAllText((Join-Path $feed 'releases.json'), '[' + ($release | ConvertTo-Json -Depth 5) + ']')
}
$server = Start-Job -ArgumentList $feed, $port {
    param($feed, $port)
    $listener = New-Object System.Net.HttpListener
    $listener.Prefixes.Add("http://127.0.0.1:$port/")
    $listener.Start()
    while ($true) {
        $context = $listener.GetContext()
        if ($context.Request.Url.AbsolutePath -eq '/stop') { $context.Response.Close(); return }
        try {
            $path = Join-Path $feed $context.Request.Url.AbsolutePath.TrimStart('/')
            if (Test-Path $path -PathType Leaf) {
                $bytes = [System.IO.File]::ReadAllBytes($path)
                $context.Response.ContentLength64 = $bytes.Length
                $context.Response.OutputStream.Write($bytes, 0, $bytes.Length)
            } else { $context.Response.StatusCode = 404 }
            $context.Response.Close()
        } catch { }
    }
}

# ---------- scenarios ----------
$env:MDM_TEST_FEED = "http://127.0.0.1:$port/"
$env:MDM_TEST_KEY = Get-Content (Join-Path $work 'public.txt')
$env:MDM_TEST_TRACE = $trace
$script:failed = 0
function Check([bool]$ok, [string]$what) { if (-not $ok) { $script:failed++ }; Write-Host "$(if ($ok) { 'ok  ' } else { 'FAIL' })  $what" }
function Get-App([string]$folder) { @(Get-Process MidiDrumMapper -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($folder, 'OrdinalIgnoreCase') }) }
function Stop-App([string]$folder) { Get-App $folder | ForEach-Object { Stop-Process -Id $_.Id -Force; [void]$_.WaitForExit(5000) } }
function Wait-Trace([string]$pattern, [int]$seconds = 60) {
    for ($end = (Get-Date).AddSeconds($seconds); (Get-Date) -lt $end; Start-Sleep -Milliseconds 200) {
        if ((Test-Path $trace) -and (Select-String $trace -Pattern $pattern -Quiet)) { return $true }
    }
    return $false
}
# A kit, a profile, a session and settings, as the user would have.
function New-Data([string]$local, [string]$files) {
    foreach ($d in 'drums', 'profiles', 'sessions') { New-Item -ItemType Directory -Force (Join-Path $files $d) | Out-Null }
    New-Item -ItemType Directory -Force $local | Out-Null
    $fixtures = Join-Path $root 'tests\MidiDrumMapper.Tests\Fixtures'
    Copy-Item (Join-Path $fixtures 'drums\*') (Join-Path $files 'drums'); Copy-Item (Join-Path $fixtures 'profiles\*') (Join-Path $files 'profiles')
    Set-Content (Join-Path $files 'sessions\a.csv') 'session'
    @{ LastProfile = (Join-Path $files 'profiles\five-lane.json'); Language = 'pt-BR'; LanguageOver = $null } | ConvertTo-Json -Compress | Set-Content (Join-Path $local 'settings.json')
}
function Get-Hashes([string]$folder) { (Get-ChildItem $folder -Recurse -File | Where-Object { $_.FullName -notmatch '\\updates\\' -and $_.Name -ne 'settings.json' } | Sort-Object FullName | ForEach-Object { "$($_.FullName) $((Get-FileHash $_.FullName).Hash)" }) -join "`n" }
function Get-Version([string]$folder) { (Get-Item (Join-Path $folder 'MidiDrumMapper.exe')).VersionInfo.ProductVersion -replace '\+.*' }

function Test-Update([string]$name, [string]$kind, [string]$version, [string]$damage, [string]$expect, [string]$endVersion) {
    if ($Only -and $name -notin $Only -or $kind -eq 'all-users' -and $name -notin $Only) { return }
    Write-Host "`n$name"
    if (Test-Path $trace) { Remove-Item $trace }
    $case = Join-Path $work "run\$name"
    if (Test-Path $case) { Remove-Item $case -Recurse -Force }
    $app = Join-Path $case 'MIDI Drum Mapper'
    if ($kind -eq 'portable') {
        [System.IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $packages 'MIDI-Drum-Mapper-0.2.0-portable-win-x64.zip'), $case)
        $env:MIDI_DRUM_MAPPER_HOME = $null
        $files = $local = Join-Path $app 'Data'
    } else {
        $env:MIDI_DRUM_MAPPER_HOME = Join-Path $case 'home'
        $files = Join-Path $case 'home\Documents\MIDI Drum Mapper'; $local = Join-Path $case 'home\LocalAppData\MidiDrumMapper'
        $setup = Start-Process (Join-Path $packages 'MIDI-Drum-Mapper-0.2.0-setup-win-x64.exe') "/VERYSILENT /NORESTART $(if ($kind -eq 'all-users') { '/ALLUSERS' } else { '/CURRENTUSER' }) /LANG=ptbr /TASKS= /DIR=`"$app`"" -Wait -PassThru
        if ($setup.ExitCode -ne 0) { throw "installing 0.2.0 failed: $($setup.ExitCode)" }
    }
    New-Data $local $files
    $before = Get-Hashes $files
    $shown = Get-Content (Join-Path $local 'settings.json') -Raw | ConvertFrom-Json
    Publish-Release $version $damage
    try {
        Start-Process (Join-Path $app 'MidiDrumMapper.exe') -WorkingDirectory $app
        # Once the update is on its way (or refused), nothing newer: the version that opens must not start another.
        $moving = Wait-Trace 'Installing|Damaged|NotOfficial'
        if ($kind -eq 'all-users') { Write-Host '      Windows asks for permission now.' }
        [System.IO.File]::WriteAllText((Join-Path $feed 'releases.json'), '[]')
        Check ($moving -and (Wait-Trace $expect)) "says: $expect"
        Start-Sleep -Milliseconds 1500
        $open = Get-App $app
        Check ($open.Count -eq 1 -and $open[0].Path -eq (Join-Path $app 'MidiDrumMapper.exe') -and $open[0].MainWindowTitle -like 'MIDI Drum Mapper*') "one window open: $($open.Path) $($open.MainWindowTitle)"
        Check ((Get-Version $app) -eq $endVersion) "version on disk: $(Get-Version $app)"
        Check ((Get-Hashes $files) -eq $before) 'kits, profiles and sessions identical, byte for byte'
        $settings = Get-Content (Join-Path $local 'settings.json') -Raw | ConvertFrom-Json
        Check ($settings.LastProfile -eq $shown.LastProfile -and $settings.Language -eq 'pt-BR' -and $null -eq $settings.UpdatingTo) 'settings kept'
        Check (@(Get-ChildItem $app -File | Where-Object { $_.Name -match '\.(new|part|tmp)$' }).Count -eq 0 -and @(Get-ChildItem $local -Recurse -Filter *.part).Count -eq 0) 'no leftovers'
        Stop-App $app
        if ($expect -like '*Atualizado*') { # the next normal start clears the package and the backup
            Start-Process (Join-Path $app 'MidiDrumMapper.exe') -WorkingDirectory $app
            Start-Sleep 3
            Check (-not (Test-Path (Join-Path $local 'updates'))) 'next start: package and backup deleted'
        }
    } finally {
        Get-Content $trace -ErrorAction SilentlyContinue | Group-Object | ForEach-Object { "        $($_.Name)$(if ($_.Count -gt 1) { " x$($_.Count)" })" } | Write-Host
        Stop-App $case
        if ($kind -ne 'portable') {
            $uninstall = Join-Path $app 'unins000.exe'
            if (Test-Path $uninstall) { Start-Process $uninstall '/VERYSILENT /NORESTART' -Wait }
        }
    }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$PSDefaultParameterValues['Get-Content:Encoding'] = 'utf8'
try {
    Test-Update 'portable' portable 0.3.0 '' '^Atualizado para a vers' 0.3.0
    Test-Update 'portable-damaged' portable 0.3.0 package '0.2.0 Available Damaged' 0.2.0
    Test-Update 'portable-unsigned' portable 0.3.0 list '0.2.0 Available NotOfficial' 0.2.0
    Test-Update 'portable-broken' portable 0.4.0 '' '0.2.0\.$' 0.2.0
    Test-Update 'installed' installed 0.3.0 '' '^Atualizado para a vers' 0.3.0
    Test-Update 'installed-damaged' installed 0.3.0 package '0.2.0 Available Damaged' 0.2.0
    Test-Update 'installed-refused' installed 0.4.0 '' '0.2.0 Ready NotInstalled' 0.2.0
    # Only when named in -Only: Windows asks for permission three times (install, update, uninstall).
    Test-Update 'all-users' all-users 0.3.0 '' '^Atualizado para a vers' 0.3.0
    Test-Update 'all-users-refused' all-users 0.3.0 '' '0.2.0 Ready NotInstalled' 0.2.0 # answer No to the second one
} finally {
    try { [void](Invoke-WebRequest "http://127.0.0.1:$port/stop" -UseBasicParsing) } catch { } # it waits for a request: Stop-Job alone would hang
    Remove-Job $server -Force
}
Write-Host "`n$script:failed failed"
exit $script:failed
