# Signs a file with the update key and writes the signature beside it (<file>.sig, base64), then checks it the way the
# app does, with the public key the app carries.
param([Parameter(Mandatory)][string]$File, [Parameter(Mandatory)][string]$KeyFile, [Parameter(Mandatory)][string]$PublicKey)
$ErrorActionPreference = 'Stop'
$sha256 = [System.Security.Cryptography.HashAlgorithmName]::SHA256
$data = [System.IO.File]::ReadAllBytes($File)

$key = [System.Security.Cryptography.CngKey]::Import([Convert]::FromBase64String((Get-Content $KeyFile -Raw).Trim()), [System.Security.Cryptography.CngKeyBlobFormat]::Pkcs8PrivateBlob)
$signature = (New-Object System.Security.Cryptography.ECDsaCng $key).SignData($data, $sha256)

$spki = [Convert]::FromBase64String($PublicKey)
if ($spki.Length -ne 91) { throw 'The public key in the app is not a P-256 key.' }
$blob = [byte[]]([BitConverter]::GetBytes(0x31534345) + [BitConverter]::GetBytes(32) + $spki[27..90]) # EccPublicBlob
$public = New-Object System.Security.Cryptography.ECDsaCng ([System.Security.Cryptography.CngKey]::Import($blob, [System.Security.Cryptography.CngKeyBlobFormat]::EccPublicBlob))
if ($signature.Length -ne 64 -or -not $public.VerifyData($data, $signature, $sha256)) { throw "The key in $KeyFile is not the one the app trusts." }
[System.IO.File]::WriteAllText("$File.sig", [Convert]::ToBase64String($signature) + "`n")
