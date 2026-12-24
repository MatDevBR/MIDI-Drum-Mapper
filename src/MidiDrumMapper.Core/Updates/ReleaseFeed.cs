using System.Text.Json;
using System.Text.RegularExpressions;

namespace MidiDrumMapper.Core.Updates;

/// <summary>How this copy of the app updates: with the installer, or by swapping its own files.</summary>
public enum PackageKind { Installer, Portable }

/// <summary>A published version this copy can move to. Package is null for a copy that can't update itself.</summary>
public sealed record Release(SemVer Version, string Tag, string? Package, long Size, string Notes);

/// <summary>Reads GitHub's list of releases (GET /repos/{owner}/{repo}/releases).</summary>
public static partial class ReleaseFeed
{
    public const string Sums = "SHA256SUMS.txt", Signature = "SHA256SUMS.txt.sig";
    private const int NotesLimit = 20_000;

    /// <summary>The names build\release.ps1 gives. They carry the version, so a signed list of an old release never fits a new one.</summary>
    public static string PackageName(SemVer version, PackageKind kind) =>
        $"MIDI-Drum-Mapper-{version}-{(kind == PackageKind.Installer ? "setup-win-x64.exe" : "portable-win-x64.zip")}";

    /// <summary>
    /// The highest version above the installed one, or null. Drafts, pre-releases and releases without this copy's
    /// package, the hashes or their signature are skipped: they can't be installed. Throws JsonException on other content.
    /// </summary>
    public static Release? Newest(string json, SemVer installed, PackageKind? kind)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException("not a list of releases");
        Release? newest = null;
        foreach (var r in doc.RootElement.EnumerateArray())
        {
            if (r.ValueKind != JsonValueKind.Object || Flag(r, "draft") || Flag(r, "prerelease")) continue;
            if (Text(r, "tag_name") is not { } tag || SemVer.Parse(tag) is not { Pre: "" } version) continue;
            if (version.CompareTo(newest?.Version ?? installed) <= 0) continue;
            string? package = null;
            long size = 0;
            if (kind is { } k)
            {
                package = PackageName(version, k);
                size = Size(r, package);
                if (size <= 0 || Size(r, Sums) <= 0 || Size(r, Signature) <= 0) continue;
            }
            newest = new(version, tag, package, size, Text(r, "body") ?? "");
        }
        return newest;
    }

    private static bool Flag(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
    private static string? Text(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>Size of the release's file with this name; 0 when it is missing or still being uploaded.</summary>
    private static long Size(JsonElement release, string name)
    {
        if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return 0;
        foreach (var a in assets.EnumerateArray())
            if (a.ValueKind == JsonValueKind.Object && Text(a, "name") == name && Text(a, "state") == "uploaded" && a.TryGetProperty("size", out var s) && s.TryGetInt64(out long size)) return size;
        return 0;
    }

    /// <summary>
    /// The notes for one language as plain text. A release has the English notes first and the Portuguese ones under
    /// "## Português" (docs/RELEASING.md); each part ends at its first "---", which install steps go below.
    /// </summary>
    public static string Notes(string body, string language)
    {
        var lines = body.ReplaceLineEndings("\n").Split('\n').ToList();
        int portuguese = lines.FindIndex(l => PortugueseTitle().IsMatch(l));
        if (portuguese >= 0) lines = language == Lang.Brazilian ? lines[(portuguese + 1)..] : lines[..portuguese];
        int end = lines.FindIndex(l => l.Trim() == "---");
        if (end >= 0) lines = lines[..end];
        string text = string.Join('\n', lines.Select(Plain));
        text = BlankLines().Replace(text, "\n\n").Trim();
        return text.Length > NotesLimit ? text[..NotesLimit] + "…" : text;
    }

    private static string Plain(string line)
    {
        line = Bullet().Replace(line, "$1• ");
        line = Title().Replace(line, "");
        line = Image().Replace(line, "");
        line = Link().Replace(line, "$1");
        line = Tag().Replace(line, "");
        line = line.Replace("**", "").Replace("`", "");
        // Control characters have no place in a text box; the rest shows as written.
        return new string(line.Where(c => !char.IsControl(c)).ToArray()).TrimEnd();
    }

    [GeneratedRegex(@"^##\s+Português\s*$")] private static partial Regex PortugueseTitle();
    [GeneratedRegex(@"\n{3,}")] private static partial Regex BlankLines();
    [GeneratedRegex(@"^(\s*)[-*+]\s+")] private static partial Regex Bullet();
    [GeneratedRegex(@"^#{1,6}\s+")] private static partial Regex Title();
    [GeneratedRegex(@"!\[[^\]]*\]\([^)]*\)")] private static partial Regex Image();
    [GeneratedRegex(@"\[([^\]]*)\]\([^)]*\)")] private static partial Regex Link();
    [GeneratedRegex(@"</?[A-Za-z][^>]*>|<!--.*?-->")] private static partial Regex Tag();
}
