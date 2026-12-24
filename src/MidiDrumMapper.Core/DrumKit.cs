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

/// <summary>The pieces the kit drawing has, each in a fixed place, then Extra: a pad of its own (third tom, second
/// crash, cowbell) drawn in the extra row under the kit.</summary>
public enum PadPiece { HiHat, HhPedal, Crash, Splash, Ride, Snare, Tom1, Tom2, FloorTom, Kick, Extra }

/// <summary>What an extra pad is, for its drawing and glyph. The fixed pieces have their own.</summary>
public enum PadKind { Drum, Cymbal, Percussion }

/// <summary>One physical pad: its piece in the drawing, its name and every note it sends (zones: head, rim, bow, edge).
/// Kind: extra pads only.</summary>
public sealed record KitPad(PadPiece Piece, string Name, IReadOnlyList<int> Notes, PadKind? Kind = null)
{
    [JsonIgnore] public bool Cymbal => Piece is PadPiece.HiHat or PadPiece.Crash or PadPiece.Splash or PadPiece.Ride
        || (Piece == PadPiece.Extra && Kind == PadKind.Cymbal);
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
    /// <summary>
    /// The ten fixed pieces in <see cref="PadPiece"/> order, then the extra pads; their notes are confirmed zones.
    /// Null = no zone confirmed yet, and not written: set only when the user edits a pad, so a kit file never changes
    /// on its own. A fixed piece with no confirmed zone gets General MIDI suggestions (<see cref="Zones"/>).
    /// </summary>
    public List<KitPad>? Pads { get; set; }

    /// <summary>Extra pads drawn under the kit, at most.</summary>
    public const int MaxExtraPads = 8;

    /// <summary>The notes most modules send, per piece. Hi-hat pedal 44 is a pad of its own, never part of the hi-hat.</summary>
    public static readonly IReadOnlyList<KitPad> GeneralMidiPads =
    [
        new(PadPiece.HiHat, "Hi-hat", [42, 46]),
        new(PadPiece.HhPedal, "HH pedal", [44]),
        new(PadPiece.Crash, "Crash", [49, 57]),
        new(PadPiece.Splash, "Splash", [55, 52]),
        new(PadPiece.Ride, "Ride", [51, 53, 59]),
        new(PadPiece.Snare, "Snare", [38, 37, 40]),
        new(PadPiece.Tom1, "Tom 1", [48, 50]),
        new(PadPiece.Tom2, "Tom 2", [45, 47]),
        new(PadPiece.FloorTom, "Floor tom", [41, 43]),
        new(PadPiece.Kick, "Kick", [35, 36]),
    ];

    private static readonly IReadOnlyList<KitPad> BlankPads = GeneralMidiPads.Select(p => p with { Notes = [] }).ToList();

    /// <summary>Every pad with its confirmed zones only.</summary>
    [JsonIgnore] public IReadOnlyList<KitPad> PadList => Pads ?? BlankPads;

    /// <summary>
    /// Every pad with the notes that find it: its confirmed zones, and for a fixed piece with none, the General MIDI
    /// notes of that piece that no pad has confirmed (suggestions: <see cref="IsSuggested"/>). Same order as PadList.
    /// </summary>
    public IReadOnlyList<KitPad> Zones()
    {
        var pads = PadList;
        var confirmed = pads.SelectMany(p => p.Notes).ToHashSet();
        return pads.Select((p, i) => i < GeneralMidiPads.Count && p.Notes.Count == 0
            ? p with { Notes = GeneralMidiPads[i].Notes.Where(n => !confirmed.Contains(n)).ToList() }
            : p).ToList();
    }

    /// <summary>True when the note finds the pad only through a General MIDI suggestion, not a confirmed zone.</summary>
    public bool IsSuggested(int pad, int note) => !PadList[pad].Notes.Contains(note);

    /// <summary>Confirms the note as a zone of the pad (index in PadList), taking it off the pad that had it.
    /// Returns that pad's index, or -1.</summary>
    public int AddZone(int pad, int note)
    {
        int from = PadList.ToList().FindIndex(p => p.Notes.Contains(note));
        EditPads((p, i) => i == pad ? p with { Notes = [.. p.Notes.Where(n => n != note), note] } : p with { Notes = p.Notes.Where(n => n != note).ToList() });
        return from == pad ? -1 : from;
    }

    /// <summary>Takes the note off its pad. Lanes keep the note: zones only say which pad sends it.</summary>
    public void RemoveZone(int note) => EditPads((p, _) => p with { Notes = p.Notes.Where(n => n != note).ToList() });

    public void RenamePad(int pad, string name) => EditPads((p, i) => i == pad ? p with { Name = name.Trim() } : p);

    /// <summary>A pad of its own with one confirmed zone (taken off the pad that had it). Returns its index.</summary>
    public int CreatePad(string name, PadKind kind, int note)
    {
        if (PadList.Count(p => p.Piece == PadPiece.Extra) >= MaxExtraPads) throw new InvalidOperationException(Tf($"At most {MaxExtraPads} extra pads."));
        RemoveZone(note);
        Pads!.Add(new KitPad(PadPiece.Extra, name.Trim(), [note], kind));
        return Pads.Count - 1;
    }

    /// <summary>Removes an extra pad; its notes stay on their lanes. The fixed pieces cannot be deleted.</summary>
    public void DeletePad(int pad)
    {
        if (PadList[pad].Piece != PadPiece.Extra) throw new InvalidOperationException(Tr("Only extra pads can be deleted."));
        Pads = PadList.Where((_, i) => i != pad).ToList();
    }

    private void EditPads(Func<KitPad, int, KitPad> edit) => Pads = PadList.Select(edit).ToList();

    /// <summary>Takes the notes off the actions (a move to another lane: one hit then reaches one lane).</summary>
    public void Unlink(IReadOnlyCollection<int> notes, IEnumerable<string> actions)
    {
        foreach (var name in actions)
        {
            int j = Actions.FindIndex(a => a.Name == name);
            if (j >= 0 && Actions[j].Controls.Any(c => notes.Contains(c.Note)))
                Actions[j] = Actions[j] with { Controls = Actions[j].Controls.Where(c => !notes.Contains(c.Note)).ToList() };
        }
    }

    /// <summary>Adds the notes the action lacks, with its first note's filters (else the new-note defaults,
    /// Setup.NewNote), as learning does. Other actions keep theirs: see <see cref="Unlink"/>.</summary>
    public void Link(IReadOnlyCollection<int> notes, string action)
    {
        int i = Actions.FindIndex(a => a.Name == action);
        var target = Actions[i];
        var template = target.Controls.FirstOrDefault() ?? Setup.NewNote(0);
        Actions[i] = target with { Controls = [.. target.Controls, .. notes.Where(n => target.Controls.All(c => c.Note != n)).Select(n => template with { Note = n })] };
    }

    public static DrumKit FromYargBinds(YargBindSet set, string sourcePath, string? device, int? channel) => new()
    {
        Name = set.Name,
        Device = device,
        Channel = channel,
        ImportedFrom = Path.GetFileName(sourcePath),
        Actions = WithStarPower(set.Actions),
    };

    // Star Power / Overdrive: ours, not in a .yargbinds. One per group, so a pad given to it in one mode never reaches the other.
    private static readonly (string Name, DrumGroup? Group)[] StarPower =
        [("FiveLaneStarPower", DrumGroup.FiveLane), ("FourLaneStarPower", DrumGroup.FourLane)];

    /// <summary>Adds the Star Power actions an older or imported kit lacks, empty. In memory: the file gets them when the
    /// user saves the kit.</summary>
    private static List<ActionBinding> WithStarPower(IEnumerable<ActionBinding> actions)
    {
        var all = actions.ToList();
        return [.. all, .. StarPower.Where(s => all.All(a => a.Name != s.Name)).Select(Empty)];
    }

    private static ActionBinding Empty((string Name, DrumGroup? Group) a) => new(a.Name, a.Group, YargBindsImporter.DefaultActionDebounceMs, []);

    // Every action a .yargbinds v4 export holds, in its order: the shared kick, then Elite, FourLane, FiveLane.
    private static readonly (string Name, DrumGroup? Group)[] AllActions =
    [
        ("Kick", null),
        .. new[] { "Stomp", "Splash", "Snare", "ClosedHiHat", "SizzleHiHat", "OpenHiHat", "LeftCrash", "Tom1", "Tom2", "Tom3", "Ride", "RightCrash" }
            .Select(n => (n, (DrumGroup?)DrumGroup.Elite)),
        .. new[] { "RedDrum", "YellowDrum", "BlueDrum", "GreenDrum", "YellowCymbal", "BlueCymbal", "GreenCymbal" }
            .Select(n => ("FourLane" + n, (DrumGroup?)DrumGroup.FourLane)),
        .. new[] { "RedDrum", "BlueDrum", "GreenDrum", "YellowCymbal", "OrangeCymbal" }
            .Select(n => ("FiveLane" + n, (DrumGroup?)DrumGroup.FiveLane)),
    ];

    /// <summary>A kit with every action of every group and no notes, for a new user (any device, all channels).</summary>
    public static DrumKit CreateEmpty(string name) => new()
    {
        Name = name,
        Actions = WithStarPower(AllActions.Select(Empty)),
    };

    public static DrumKit Load(string path)
    {
        var kit = JsonSerializer.Deserialize<DrumKit>(File.ReadAllText(path), Json.Options)
                  ?? throw new InvalidDataException(Tf($"{path}: empty drum kit."));
        kit.Validate(path);
        kit.Actions = WithStarPower(kit.Actions);
        return kit;
    }

    public void Save(string path) => Json.SaveAtomic(path, this);

    private void Validate(string path)
    {
        if (Channel is < 1 or > 16) throw new InvalidDataException(Tf($"{path}: channel must be 1-16 or null, got {Channel}."));
        foreach (var a in Actions)
            foreach (var c in a.Controls)
            {
                if (c.Note is < 0 or > 127) throw new InvalidDataException(Tf($"{path}: {a.Name} note {c.Note} out of range 0-127."));
                if (c.MinVelocity is < 1 or > 127) throw new InvalidDataException(Tf($"{path}: {a.Name} note {c.Note} minVelocity must be 1-127."));
                if (c.DebounceMs < 0) throw new InvalidDataException(Tf($"{path}: {a.Name} note {c.Note} debounceMs must be >= 0."));
            }
        if (Pads is null) return;
        Pads = Pads.Select(p => p.Notes is null ? p with { Notes = [] } : p).ToList();
        if (Pads.Where(p => p.Piece != PadPiece.Extra).GroupBy(p => p.Piece).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new InvalidDataException(Tf($"{path}: pad {twice.Key} is listed twice."));
        if (Pads.SelectMany(p => p.Notes).GroupBy(n => n).FirstOrDefault(g => g.Count() > 1) is { } shared)
            throw new InvalidDataException(Tf($"{path}: note {shared.Key} is in two pads."));
        if (Pads.SelectMany(p => p.Notes).Where(n => n is < 0 or > 127).Select(n => (int?)n).FirstOrDefault() is { } bad)
            throw new InvalidDataException(Tf($"{path}: pad note {bad} out of range 0-127."));
        if (Pads.Count(p => p.Piece == PadPiece.Extra) > MaxExtraPads)
            throw new InvalidDataException(Tf($"{path}: at most {MaxExtraPads} extra pads."));
        // Fixed pieces in their order (one left out of the file has its default name and no zone), then the extras.
        Pads =
        [
            .. GeneralMidiPads.Select(gm => Pads.FirstOrDefault(p => p.Piece == gm.Piece) is { } p
                ? p with { Name = string.IsNullOrWhiteSpace(p.Name) ? gm.Name : p.Name, Kind = null }
                : gm with { Notes = [] }),
            .. Pads.Where(p => p.Piece == PadPiece.Extra)
                .Select(p => p with { Name = string.IsNullOrWhiteSpace(p.Name) ? "Extra pad" : p.Name, Kind = p.Kind ?? PadKind.Drum }),
        ];
    }
}
