using System.Text.Json;
using System.Text.Json.Serialization;

namespace MidiDrumMapper.Core;

/// <summary>One game's output: which drum kit and group, which key each action presses, and for how long.</summary>
public sealed class Profile
{
    public string Name { get; set; } = "";
    /// <summary>Path to the drum kit JSON, relative to this profile file.</summary>
    public string Drums { get; set; } = "";
    public DrumGroup Group { get; set; }
    public int HoldMs { get; set; } = 25;
    /// <summary>Action name (e.g. Kick, FiveLaneRedDrum) to key name (e.g. Space, D). Order = display order.</summary>
    public Dictionary<string, string> Keys { get; set; } = [];

    [JsonIgnore] public string FilePath { get; private set; } = "";
    [JsonIgnore] public string DrumsPath => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(FilePath)!, Drums));

    public static Profile Load(string path)
    {
        var p = JsonSerializer.Deserialize<Profile>(File.ReadAllText(path), Json.Options)
                ?? throw new InvalidDataException($"{path}: empty profile.");
        p.FilePath = Path.GetFullPath(path);
        if (p.HoldMs is < 1 or > 1000) throw new InvalidDataException($"holdMs must be 1-1000, got {p.HoldMs}.");
        return p;
    }

    /// <summary>Rewrites the profile file (comments in it are not kept).</summary>
    public void Save() => Json.SaveAtomic(FilePath, this);

    /// <summary>The kit's actions for this profile's group. A key bound to an action the group lacks is an error.</summary>
    public IReadOnlyList<ActionBinding> ActionsOf(DrumKit kit)
    {
        var actions = kit.Actions.ForGroup(Group);
        foreach (var name in Keys.Keys)
            if (!actions.Any(a => a.Name == name))
                throw new InvalidDataException($"keys: unknown action '{name}' for group {Group}.");
        return actions;
    }
}
