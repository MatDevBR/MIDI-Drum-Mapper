using System.Text.Json;
using System.Text.Json.Serialization;

namespace MidiDrumMapper.Core;

static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        // Local files meant to be readable (apostrophes, accents); never embedded in HTML.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Writes a temp file, then replaces the target, so a crash mid-write never leaves a truncated file.</summary>
    public static void SaveAtomic<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
        File.Move(tmp, path, overwrite: true);
    }
}

/// <summary>
/// The physical kit: device, channel and every action's notes and filters, for all groups.
/// Imported once from a .yargbinds export (never written), then edited and saved as its own JSON file.
/// </summary>
public sealed class DrumKit
{
    public string Name { get; set; } = "";
    /// <summary>Part of the MIDI input's name, case-insensitive. Null = first input.</summary>
    public string? Device { get; set; }
    /// <summary>MIDI channel 1-16. Null = all channels.</summary>
    public int? Channel { get; set; }
    public string? ImportedFrom { get; set; }
    public List<ActionBinding> Actions { get; set; } = [];

    public static DrumKit FromYargBinds(YargBindSet set, string sourcePath, string? device, int? channel) => new()
    {
        Name = set.Name,
        Device = device,
        Channel = channel,
        ImportedFrom = Path.GetFileName(sourcePath),
        Actions = set.Actions.ToList(),
    };

    public static DrumKit Load(string path)
    {
        var kit = JsonSerializer.Deserialize<DrumKit>(File.ReadAllText(path), Json.Options)
                  ?? throw new InvalidDataException($"{path}: empty drum kit.");
        kit.Validate(path);
        return kit;
    }

    public void Save(string path) => Json.SaveAtomic(path, this);

    private void Validate(string path)
    {
        if (Channel is < 1 or > 16) throw new InvalidDataException($"{path}: channel must be 1-16 or null, got {Channel}.");
        foreach (var a in Actions)
            foreach (var c in a.Controls)
            {
                if (c.Note is < 0 or > 127) throw new InvalidDataException($"{path}: {a.Name} note {c.Note} out of range 0-127.");
                if (c.MinVelocity is < 1 or > 127) throw new InvalidDataException($"{path}: {a.Name} note {c.Note} minVelocity must be 1-127.");
                if (c.DebounceMs < 0) throw new InvalidDataException($"{path}: {a.Name} note {c.Note} debounceMs must be >= 0.");
            }
    }
}
