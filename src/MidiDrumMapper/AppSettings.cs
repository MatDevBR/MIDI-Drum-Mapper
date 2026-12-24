using System.Text.Json;
using MidiDrumMapper.Core;

namespace MidiDrumMapper;

/// <summary>
/// Where the user's files go: Documents\MIDI Drum Mapper\drums and \profiles (Documents may be redirected, e.g. by
/// OneDrive), else %LocalAppData%\MidiDrumMapper when Documents can't be written (Controlled folder access, sync
/// errors). MIDI_DRUM_MAPPER_HOME puts all of it, settings included, under one folder: a clean install for tests.
/// Portable (a portable.txt next to the exe, the ZIP release): all of it in Data\ next to the exe, nothing elsewhere.
/// </summary>
static class AppPaths
{
    private static readonly string? Home = Environment.GetEnvironmentVariable("MIDI_DRUM_MAPPER_HOME") is { Length: > 0 } h ? Path.GetFullPath(h) : null;

    /// <summary>The Data folder of a portable copy, or null when installed (or in tests, which set the home).</summary>
    public static string? Portable { get; } = Home is null && File.Exists(Path.Combine(AppContext.BaseDirectory, "portable.txt"))
        ? Path.Combine(AppContext.BaseDirectory, "Data") : null;

    /// <summary>%LocalAppData%\MidiDrumMapper: settings.json, and the files when Documents fails.</summary>
    public static string Local { get; } = Portable ?? (Home is not null ? Path.Combine(Home, "LocalAppData", "MidiDrumMapper")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MidiDrumMapper"));

    /// <summary>Folders a new kit and profile may be written to, in order: Documents first.</summary>
    public static IReadOnlyList<string> Roots { get; } = Portable is not null ? [Portable] : Documents() is { } d ? [d, Local] : [Local];

    private static string? Documents()
    {
        string docs = Home is not null ? Path.Combine(Home, "Documents") : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return docs == "" ? null : Path.Combine(docs, "MIDI Drum Mapper");
    }

    /// <summary>Folders that may hold the user's profiles: both data folders, the "profiles" folder nearest above the
    /// exe (publish\ sits in the repo next to profiles\) and the last profile's folder. Existing ones only.</summary>
    public static IEnumerable<string> ProfileDirs()
    {
        var dirs = Roots.Select(r => Path.Combine(r, "profiles")).ToList();
        if (Home is null && Portable is null)
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "profiles"))) { dirs.Add(Path.Combine(d.FullName, "profiles")); break; }
        if (AppSettings.LastProfileDir() is { } last) dirs.Add(last);
        return dirs.Where(Directory.Exists).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase);
    }
}

/// <summary>Remembers the last game profile, an unfinished setup, the language picked in the menu, the automatic update check and an update under way, in settings.json (see <see cref="AppPaths.Local"/>).
/// Losing it is harmless: the next start asks again.</summary>
static class AppSettings
{
    /// <summary>Setup step 3 not finished for Profile: the hits heard so far, as "Action:note".</summary>
    public sealed record SetupState(string Profile, List<string> Tested);

    private sealed record Data(string? LastProfile, SetupState? Setup = null, string? Language = null, string? LanguageOver = null, bool CheckUpdates = true, string? UpdatingTo = null);

    private static readonly string FilePath = Path.Combine(AppPaths.Local, "settings.json");

    private static Data Read()
    {
        try { return JsonSerializer.Deserialize<Data>(File.ReadAllText(FilePath)) ?? new(null); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new(null); }
    }

    private static void Write(Data data)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.Local);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(data));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* next start asks again */ }
    }

    /// <summary>The last profile opened, or null if none or the file is gone.</summary>
    public static string? LastProfile() => Read().LastProfile is { } p && File.Exists(p) ? p : null;

    /// <summary>The folder of the last profile, even when the file itself is gone (its neighbours may be there).</summary>
    public static string? LastProfileDir() => Read().LastProfile is { } p ? Path.GetDirectoryName(p) : null;

    public static void SaveLastProfile(string path) => Write(Read() with { LastProfile = Path.GetFullPath(path) });

    /// <summary>The unfinished setup of this profile, or null.</summary>
    public static SetupState? Setup(string profile) =>
        Read().Setup is { } s && string.Equals(s.Profile, Path.GetFullPath(profile), StringComparison.OrdinalIgnoreCase) ? s with { Tested = s.Tested ?? [] } : null;

    /// <summary>What the installer wrote next to the exe (installer\MidiDrumMapper.iss); null in a portable copy.</summary>
    private static string? InstalledLanguage()
    {
        try { return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "language.txt")).Trim(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>The language to open in: see Lang.Pick.</summary>
    public static string Language()
    {
        var data = Read();
        return Lang.Pick(data.Language, data.LanguageOver, InstalledLanguage(), System.Globalization.CultureInfo.CurrentUICulture.Name);
    }

    public static void SaveLanguage(string language) => Write(Read() with { Language = language, LanguageOver = InstalledLanguage() });

    /// <summary>Look for new versions by itself (the Updates window); on until turned off.</summary>
    public static bool CheckUpdates() => Read().CheckUpdates;

    public static void SaveCheckUpdates(bool on) => Write(Read() with { CheckUpdates = on });

    /// <summary>The version being installed when the app closed for it: the next start says how it went. Null: none.</summary>
    public static string? UpdatingTo() => Read().UpdatingTo;

    public static void SaveUpdatingTo(string? version)
    {
        if (Read() is var data && data.UpdatingTo != version) Write(data with { UpdatingTo = version });
    }

    /// <summary>One setup at a time: a new one replaces the last; null clears it (Save &amp; Finish).</summary>
    public static void SaveSetup(SetupState? setup) => Write(Read() with { Setup = setup });
}
