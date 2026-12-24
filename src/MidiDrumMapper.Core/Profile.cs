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
    /// <summary>Written only by profiles created with layouts; null in older ones, which then keep their exact
    /// behaviour (see <see cref="ProcessorActions"/>). Never added to a file on its own.</summary>
    public LayoutId? Layout { get; set; }
    public int HoldMs { get; set; } = 25;
    /// <summary>Action name (e.g. Kick, FiveLaneRedDrum) to key name (e.g. Space, D). Order = display order.</summary>
    public Dictionary<string, string> Keys { get; set; } = [];

    [JsonIgnore] public string FilePath { get; private set; } = "";
    [JsonIgnore] public string DrumsPath => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(FilePath)!, Drums));

    public static Profile Load(string path)
    {
        var p = JsonSerializer.Deserialize<Profile>(File.ReadAllText(path), Json.Options)
                ?? throw new InvalidDataException(Tf($"{path}: empty profile."));
        p.FilePath = Path.GetFullPath(path);
        if (p.HoldMs is < 1 or > 1000) throw new InvalidDataException(Tf($"holdMs must be 1-1000, got {p.HoldMs}."));
        if (p.Layout is { } id && Layouts.Get(id).Group != p.Group)
            throw new InvalidDataException(Tf($"layout {id} needs group {Layouts.Get(id).Group}, got {p.Group}."));
        return p;
    }

    /// <summary>Rewrites the profile file (comments in it are not kept).</summary>
    public void Save() => Json.SaveAtomic(FilePath, this);

    /// <summary>Writes this profile to a new file and makes it the profile's file. Refuses to overwrite one.</summary>
    public void SaveAs(string path)
    {
        if (File.Exists(path)) throw new IOException(Tf($"{Path.GetFileName(path)} already exists."));
        FilePath = Path.GetFullPath(path);
        Save();
    }

    /// <summary>The kit's actions for this profile's group. A key bound to an action the group lacks is an error.</summary>
    public IReadOnlyList<ActionBinding> ActionsOf(DrumKit kit)
    {
        var actions = kit.Actions.ForGroup(Group);
        foreach (var name in Keys.Keys)
            if (!actions.Any(a => a.Name == name))
                throw new InvalidDataException(Tf($"keys: unknown action '{name}' for group {Group}."));
        return actions;
    }

    /// <summary>
    /// The actions the processor runs. Same as <see cref="ActionsOf"/>, except for a written 4 Lanes layout, where
    /// each cymbal's notes feed the drum of its colour (one lane, one key, one press per strike).
    /// </summary>
    public IReadOnlyList<ActionBinding> ProcessorActions(DrumKit kit) =>
        Layout is { } id ? Layouts.Merge(Layouts.Get(id), ActionsOf(kit)) : ActionsOf(kit);
}
