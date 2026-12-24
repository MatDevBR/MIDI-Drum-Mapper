namespace MidiDrumMapper.Core;

/// <summary>First use: filters of a note the user adds, file names, writing a new kit and its first profile, and which
/// lanes a real hit has reached (setup step 3).</summary>
public static class Setup
{
    /// <summary>
    /// Filters of a note added without a note to copy (learn, link, an accepted suggestion). Min velocity 1
    /// would turn crosstalk and pad retriggers into key presses; the owner's calibrated kit uses 35-37 and 25 ms. 20
    /// still lets soft strokes on other kits through. 25 ms still allows 40 hits a second on one note. Both are editable
    /// per note; imported YARG files keep their own values.
    /// </summary>
    public const int NewNoteMinVelocity = 20;
    public const long NewNoteDebounceMs = 25;

    public static ControlBinding NewNote(int note) => new(note, NewNoteMinVelocity, null, NewNoteDebounceMs, DebounceMode.Press);

    /// <summary>A name a file can have: ":" becomes " -" (game titles), other invalid characters go.</summary>
    public static string FileName(string name) =>
        string.Concat(name.Replace(":", " -").Where(c => !Path.GetInvalidFileNameChars().Contains(c))).Trim();

    /// <summary>name, else "name 2", "name 3"...: the first with no dir\name.json yet.</summary>
    public static string FreeName(string dir, string name)
    {
        string free = name;
        for (int i = 2; File.Exists(Path.Combine(dir, free + ".json")); i++) free = $"{name} {i}";
        return free;
    }

    /// <summary>The key name profiles use (KeyNames.Parse) for a Windows virtual key; null for keys a game can't take
    /// (Shift, Ctrl, Alt...).</summary>
    public static string? KeyName(int virtualKey) =>
        virtualKey == 0x20 ? "Space" : Enum.IsDefined((ConsoleKey)virtualKey) ? ((ConsoleKey)virtualKey).ToString() : null;

    /// <summary>
    /// Writes root\drums\kitName.json and root\profiles\profileName.json, the profile pointing at the kit. Never
    /// overwrites: an existing file is an InvalidOperationException, so an IOException or UnauthorizedAccessException
    /// always means the folder can't be written (the caller may try another one). If the profile fails, the new kit
    /// is removed: nothing is left half done.
    /// </summary>
    public static string Create(string root, DrumKit kit, string kitName, Profile profile, string profileName)
    {
        string drums = Path.Combine(root, "drums", kitName + ".json"), path = Path.Combine(root, "profiles", profileName + ".json");
        if (File.Exists(drums)) throw new InvalidOperationException(Tf($"A drum kit named \"{kitName}\" already exists."));
        if (File.Exists(path)) throw new InvalidOperationException(Tf($"A profile named \"{profileName}\" already exists."));
        kit.Save(drums);
        try
        {
            profile.Drums = $"../drums/{kitName}.json";
            profile.SaveAs(path);
        }
        catch
        {
            File.Delete(drums);
            throw;
        }
        return Path.GetFullPath(path);
    }

    /// <summary>
    /// The layout's lanes a real hit reached: a (action, note) heard as a hit whose note is still bound in that lane.
    /// An accepted suggestion never counts: only a hit does. Optional lanes are not part of the test.
    /// </summary>
    public static IReadOnlyList<string> TestedLanes(Profile p, DrumKit kit, IReadOnlySet<(string Action, int Note)> hits)
    {
        if (Layouts.Infer(p) is not { } id) return [];
        var layout = Layouts.Get(id);
        var actions = kit.Actions.ForGroup(layout.Group);
        bool Bound(Lane l, int note) => actions.Any(a => l.Actions.Contains(a.Name) && a.Controls.Any(c => c.Note == note));
        return layout.Lanes.Where(l => !l.Optional && hits.Any(h => l.Actions.Contains(h.Action) && Bound(l, h.Note))).Select(l => l.Name).ToList();
    }
}
