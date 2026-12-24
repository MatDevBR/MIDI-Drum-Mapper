namespace MidiDrumMapper.Core;

/// <summary>What the game sees: a franchise and one of its drum modes. FiveLane uses YARG's FiveLane group, the others
/// FourLane. The names are written in profiles: never rename one.</summary>
public enum LayoutId { FiveLane, FourLane, ProDrums, RockBandFourLane }

/// <summary>One input the game sees. The first action is the lane's own; the others (4 Lanes: the cymbal of the same
/// colour) feed it too. Optional: Star Power / Overdrive, never required, suggested or counted.</summary>
public sealed record Lane(string Name, bool Cymbal, IReadOnlyList<string> Actions, bool Optional = false);

/// <summary>Keys: the mode's default keys, action name to key name. Available: false for a mode the setup shows but
/// does not create yet (profiles that already use it still open).</summary>
public sealed record Layout(LayoutId Id, string Franchise, string Mode, DrumGroup Group, IReadOnlyList<Lane> Lanes,
    IReadOnlyDictionary<string, string> Keys, bool Available = true)
{
    public string Name => $"{Franchise} — {Mode}";
}

/// <summary>A lane the profile cannot play yet: no note bound, or no key.</summary>
public sealed record PendingLane(string Lane, bool NoNote, bool NoKey);

/// <summary>A note proposed for an empty action. FromKit: the kit says which pad sends it (a confirmed zone, or a lane of
/// another mode fed by that pad alone); else a General MIDI guess. Never applied by this class.</summary>
public sealed record Suggestion(string Action, int Note, bool FromKit = false);

public static class Layouts
{
    public static readonly Layout FiveLane = new(LayoutId.FiveLane, "Guitar Hero", "5 Lanes", DrumGroup.FiveLane,
        [
            new(Tr("Kick"), false, ["Kick"]),
            new(Tr("Red"), false, ["FiveLaneRedDrum"]),
            new(Tr("Yellow cymbal"), true, ["FiveLaneYellowCymbal"]),
            new(Tr("Blue"), false, ["FiveLaneBlueDrum"]),
            new(Tr("Orange cymbal"), true, ["FiveLaneOrangeCymbal"]),
            new(Tr("Green"), false, ["FiveLaneGreenDrum"]),
            new(Tr("Star Power"), false, ["FiveLaneStarPower"], Optional: true),
        ],
        new Dictionary<string, string>
        {
            ["Kick"] = "Space", ["FiveLaneRedDrum"] = "D", ["FiveLaneYellowCymbal"] = "F", ["FiveLaneBlueDrum"] = "J",
            ["FiveLaneOrangeCymbal"] = "K", ["FiveLaneGreenDrum"] = "L", ["FiveLaneStarPower"] = "Backspace",
        });

    public static readonly Layout FourLane = new(LayoutId.FourLane, "Guitar Hero", "4 Lanes", DrumGroup.FourLane,
        [
            new(Tr("Kick"), false, ["Kick"]),
            new(Tr("Red"), false, ["FourLaneRedDrum"]),
            new(Tr("Yellow"), false, ["FourLaneYellowDrum", "FourLaneYellowCymbal"]),
            new(Tr("Blue"), false, ["FourLaneBlueDrum", "FourLaneBlueCymbal"]),
            new(Tr("Green"), false, ["FourLaneGreenDrum", "FourLaneGreenCymbal"]),
            new(Tr("Star Power"), false, ["FourLaneStarPower"], Optional: true),
        ],
        new Dictionary<string, string>
        {
            ["Kick"] = "Space", ["FourLaneRedDrum"] = "D", ["FourLaneYellowDrum"] = "F", ["FourLaneBlueDrum"] = "J",
            ["FourLaneGreenDrum"] = "K", ["FourLaneStarPower"] = "Backspace",
        });

    /// <summary>The same lanes, notes and keys as Guitar Hero 4 Lanes; only the names differ.</summary>
    public static readonly Layout RockBandFourLane = FourLane with
    {
        Id = LayoutId.RockBandFourLane, Franchise = "Rock Band",
        Lanes = FourLane.Lanes.Select(l => l.Optional ? l with { Name = Tr("Overdrive") } : l).ToList(),
    };

    /// <summary>The logical inputs only. No default keys: whether a port can tell a drum from a cymbal by key is unknown,
    /// so the mode stays unavailable until one is tested.</summary>
    public static readonly Layout ProDrums = new(LayoutId.ProDrums, "Rock Band", "Pro Drums", DrumGroup.FourLane,
        [
            new(Tr("Kick"), false, ["Kick"]),
            new(Tr("Red"), false, ["FourLaneRedDrum"]),
            new(Tr("Yellow drum"), false, ["FourLaneYellowDrum"]),
            new(Tr("Blue drum"), false, ["FourLaneBlueDrum"]),
            new(Tr("Green drum"), false, ["FourLaneGreenDrum"]),
            new(Tr("Yellow cymbal"), true, ["FourLaneYellowCymbal"]),
            new(Tr("Blue cymbal"), true, ["FourLaneBlueCymbal"]),
            new(Tr("Green cymbal"), true, ["FourLaneGreenCymbal"]),
            new(Tr("Overdrive"), false, ["FourLaneStarPower"], Optional: true),
        ],
        new Dictionary<string, string>(), Available: false);

    public static IReadOnlyList<Layout> All { get; } = [FiveLane, FourLane, RockBandFourLane, ProDrums];

    public static Layout Get(LayoutId id) => All.First(l => l.Id == id);

    /// <summary>
    /// The profile's layout: the one written in it, else guessed from the group (older profiles). A FourLane profile
    /// whose cymbals press the same key as the drum of their colour is Guitar Hero 4 Lanes, otherwise Pro Drums. Elite: null.
    /// </summary>
    public static LayoutId? Infer(Profile p)
    {
        if (p.Layout is { } id) return id;
        return p.Group switch
        {
            DrumGroup.FiveLane => LayoutId.FiveLane,
            DrumGroup.FourLane => FourLane.Lanes.All(l => l.Actions.Select(a => Key(p, a)).Distinct().Count() == 1)
                ? LayoutId.FourLane : LayoutId.ProDrums,
            _ => null,
        };
    }

    private static string Key(Profile p, string action) => p.Keys.GetValueOrDefault(action)?.Trim() ?? "";

    /// <summary>Folds each lane's extra actions into its first one (4 Lanes: cymbal notes feed the drum), so the
    /// action's own gate turns a drum + cymbal strike into one press. Actions outside the layout are kept.</summary>
    internal static IReadOnlyList<ActionBinding> Merge(Layout layout, IReadOnlyList<ActionBinding> actions)
    {
        var folded = layout.Lanes.SelectMany(l => l.Actions.Skip(1)).ToHashSet();
        var byName = actions.ToDictionary(a => a.Name);
        var result = new List<ActionBinding>();
        foreach (var a in actions.Where(a => !folded.Contains(a.Name)))
        {
            var extra = layout.Lanes.FirstOrDefault(l => l.Actions[0] == a.Name)?.Actions.Skip(1)
                .Where(byName.ContainsKey).SelectMany(n => byName[n].Controls).ToList();
            result.Add(extra is { Count: > 0 } ? a with { Controls = [.. a.Controls, .. extra] } : a);
        }
        return result;
    }

    /// <summary>Lanes of the profile's layout with no note in the kit or no key. Only the layout's own lanes count:
    /// other groups, Elite, the cymbals folded into a 4 Lanes lane and optional lanes are never required.</summary>
    public static IReadOnlyList<PendingLane> Pending(Profile p, DrumKit kit)
    {
        if (Infer(p) is not { } id) return [];
        var layout = Get(id);
        var bound = kit.Actions.ForGroup(layout.Group).Where(a => a.Controls.Count > 0).Select(a => a.Name).ToHashSet();
        return layout.Lanes.Where(l => !l.Optional)
            .Select(l => new PendingLane(l.Name, !l.Actions.Any(bound.Contains), Key(p, l.Actions[0]) == ""))
            .Where(x => x.NoNote || x.NoKey)
            .ToList();
    }

    // The pads that feed each action. Star Power has none: it is never suggested.
    private static readonly Dictionary<string, PadPiece[]> PiecesOf = new()
    {
        ["Kick"] = [PadPiece.Kick],
        ["FiveLaneRedDrum"] = [PadPiece.Snare], ["FiveLaneYellowCymbal"] = [PadPiece.HiHat],
        ["FiveLaneBlueDrum"] = [PadPiece.Tom1, PadPiece.Tom2], ["FiveLaneOrangeCymbal"] = [PadPiece.Crash, PadPiece.Ride],
        ["FiveLaneGreenDrum"] = [PadPiece.FloorTom],
        ["FourLaneRedDrum"] = [PadPiece.Snare], ["FourLaneYellowDrum"] = [PadPiece.Tom1], ["FourLaneBlueDrum"] = [PadPiece.Tom2],
        ["FourLaneGreenDrum"] = [PadPiece.FloorTom], ["FourLaneYellowCymbal"] = [PadPiece.HiHat],
        ["FourLaneBlueCymbal"] = [PadPiece.Ride], ["FourLaneGreenCymbal"] = [PadPiece.Crash],
    };

    // General MIDI notes most modules send for a piece, the likeliest first. Hi-hat pedal (44) is left out: it would
    // strike on every pedal close. So are the snare's side stick (37) and the splash.
    private static readonly Dictionary<PadPiece, int[]> GeneralMidi = new()
    {
        [PadPiece.Kick] = [36, 35], [PadPiece.Snare] = [38, 40], [PadPiece.HiHat] = [42, 46], [PadPiece.Tom1] = [48, 50],
        [PadPiece.Tom2] = [45, 47], [PadPiece.FloorTom] = [43, 41], [PadPiece.Crash] = [49, 57], [PadPiece.Ride] = [51, 59, 53],
    };

    /// <summary>The pads that feed the lane in the usual arrangement, in kit order; none for Star Power.</summary>
    public static IReadOnlyList<PadPiece> Pieces(Lane lane) =>
        lane.Actions.SelectMany(a => PiecesOf.GetValueOrDefault(a, [])).Order().ToList();

    /// <summary>
    /// Notes for the layout's actions that have none yet, pad by pad: the pad's confirmed zones and the notes of a lane
    /// in the other mode that this pad alone feeds; with neither, a General MIDI guess. A note already bound in the group
    /// or known to belong to another pad is skipped. Mapped actions and the kit itself are never touched: the caller
    /// shows these as suggestions to accept or fix.
    /// </summary>
    public static IReadOnlyList<Suggestion> Suggest(DrumKit kit, LayoutId id)
    {
        var layout = Get(id);
        var actions = kit.Actions.ForGroup(layout.Group);
        var used = actions.SelectMany(a => a.Controls).Select(c => c.Note).ToHashSet();
        var lanes = kit.Actions.Where(a => a.Controls.Count > 0 && PiecesOf.ContainsKey(a.Name))
            .Select(a => (Pieces: PiecesOf[a.Name], Notes: a.Controls.Select(c => c.Note).ToList())).ToList();
        var result = new List<Suggestion>();
        foreach (var name in layout.Lanes.SelectMany(l => l.Actions))
        {
            if (actions.FirstOrDefault(a => a.Name == name) is not { Controls.Count: 0 }) continue;
            foreach (var piece in PiecesOf.GetValueOrDefault(name, []))
            {
                bool Elsewhere(int n) => kit.PadList.Any(p => p.Piece != piece && p.Notes.Contains(n))
                    || lanes.Any(l => !l.Pieces.Contains(piece) && l.Notes.Contains(n));
                var zones = kit.PadList[(int)piece].Notes;
                var known = zones.Concat(lanes.Where(l => l.Pieces is [var only] && only == piece).SelectMany(l => l.Notes)
                    .Where(n => !Elsewhere(n))).Distinct().ToList();
                // A lane two pads feed (5 lanes: both toms on Blue) with other notes than General MIDI's: this kit does
                // not follow it, so only a note already in that lane is worth a guess.
                var odd = lanes.Where(l => l.Pieces.Contains(piece) && l.Notes.Except(l.Pieces.SelectMany(p => GeneralMidi[p])).Any())
                    .SelectMany(l => l.Notes).ToList();
                var notes = known.Count > 0 ? known : GeneralMidi[piece].Where(n => !Elsewhere(n) && (odd.Count == 0 || odd.Contains(n)));
                foreach (var n in notes.Where(used.Add)) result.Add(new Suggestion(name, n, known.Count > 0));
            }
        }
        return result;
    }

    /// <summary>
    /// Binds the suggested notes: with the filters the note already has in another lane, else those of a new note
    /// (<see cref="Setup.NewNote"/>). Only actions that are still empty are touched, so a note mapped since the
    /// suggestion was made is never changed.
    /// </summary>
    public static void AcceptSuggestions(DrumKit kit, IEnumerable<Suggestion> suggestions)
    {
        var empty = kit.Actions.Where(a => a.Controls.Count == 0).Select(a => a.Name).ToHashSet();
        var tuned = kit.Actions.Where(a => a.Group != DrumGroup.Elite).SelectMany(a => a.Controls).ToLookup(c => c.Note);
        foreach (var group in suggestions.Where(s => empty.Contains(s.Action)).GroupBy(s => s.Action))
        {
            int i = kit.Actions.FindIndex(a => a.Name == group.Key);
            kit.Actions[i] = kit.Actions[i] with
            {
                Controls = group.Select(s => tuned[s.Note].FirstOrDefault() ?? Setup.NewNote(s.Note)).ToList(),
            };
        }
    }
}
