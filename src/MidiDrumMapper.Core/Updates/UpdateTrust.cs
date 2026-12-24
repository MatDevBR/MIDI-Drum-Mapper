using System.Security.Cryptography;

namespace MidiDrumMapper.Core.Updates;

/// <summary>
/// Is this file the one the project published? The SHA-256 alone only shows that the download is whole: whoever can
/// change a release can change its hash too. So the list of hashes is signed (ECDSA P-256, build\release.ps1) with a key
/// that is never on GitHub, and the app carries the public half. This is not a Windows code signature (Authenticode).
/// </summary>
public static class UpdateTrust
{
    /// <summary>signature: base64 of r and s (64 bytes); publicKey: base64 of the SubjectPublicKeyInfo.</summary>
    public static bool IsSigned(byte[] sums, string signature, string publicKey)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            return key.KeySize == 256 && key.VerifyData(sums, Convert.FromBase64String(signature.Trim()), HashAlgorithmName.SHA256);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException) { return false; }
    }

    /// <summary>The file's hash in a "hash  name" list (sha256sum); null unless it is there exactly once.</summary>
    public static string? HashOf(string sums, string file)
    {
        var hashes = sums.Split('\n').Select(l => l.TrimEnd('\r').Split("  ", 2)).Where(p => p.Length == 2 && p[1] == file).Select(p => p[0]).ToList();
        return hashes.Count == 1 && hashes[0].Length == 64 && hashes[0].All(char.IsAsciiHexDigit) ? hashes[0].ToLowerInvariant() : null;
    }

    public static string Sha256(Stream file) => Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
}
