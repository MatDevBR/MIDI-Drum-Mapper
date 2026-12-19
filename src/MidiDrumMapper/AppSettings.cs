using System.Text.Json;

namespace MidiDrumMapper;

/// <summary>Remembers the last game profile, in %LocalAppData%\MidiDrumMapper\settings.json. Losing it is harmless.</summary>
static class AppSettings
{
    private sealed record Data(string? LastProfile);

    private static readonly string FilePath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MidiDrumMapper", "settings.json");

    /// <summary>The last profile opened, or null if none or the file is gone.</summary>
    public static string? LastProfile()
    {
        try
        {
            return JsonSerializer.Deserialize<Data>(File.ReadAllText(FilePath))?.LastProfile is { } p && File.Exists(p) ? p : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    public static void SaveLastProfile(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(new Data(Path.GetFullPath(path))));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* next start asks again */ }
    }
}
