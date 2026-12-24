# Makes the key that signs the updates (ECDSA P-256). Run once: every copy of the app carries the public half and
# refuses an update signed with another key. Never replaces a key.
# The private key stays on this computer, out of the repository. Keep a copy in a password manager: without it, no
# installed copy can update itself again; with it, someone else could sign an update.
# Usage: powershell -ExecutionPolicy Bypass -File build\new-signing-key.ps1
param([string]$KeyFile = "$env:USERPROFILE\.midi-drum-mapper\update-signing-key.txt")
$ErrorActionPreference = 'Stop'
if (Test-Path $KeyFile) { throw "$KeyFile already exists. It was not changed." }

$options = New-Object System.Security.Cryptography.CngKeyCreationParameters
$options.ExportPolicy = [System.Security.Cryptography.CngExportPolicies]::AllowPlaintextExport
$key = [System.Security.Cryptography.CngKey]::Create([System.Security.Cryptography.CngAlgorithm]::ECDsaP256, [NullString]::Value, $options) # no name: not kept in Windows' key store
$private = [Convert]::ToBase64String($key.Export([System.Security.Cryptography.CngKeyBlobFormat]::Pkcs8PrivateBlob))
$point = $key.Export([System.Security.Cryptography.CngKeyBlobFormat]::EccPublicBlob) # 8-byte header, X, Y
$prefix = [Convert]::FromBase64String('MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE') # SubjectPublicKeyInfo of an uncompressed P-256 point

New-Item -ItemType Directory -Force (Split-Path $KeyFile) | Out-Null
[System.IO.File]::WriteAllText($KeyFile, $private)
Write-Host "Private key: $KeyFile  (keep a copy in a password manager)"
Write-Host 'Public key, for Updater.PublicKey in src\MidiDrumMapper\Updater.cs:'
[Convert]::ToBase64String([byte[]]($prefix + $point[8..71]))
