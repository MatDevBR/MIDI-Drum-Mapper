using System.Security.Cryptography;
using MidiDrumMapper.Core;

namespace MidiDrumMapper.Tests;

public class LayoutTests
{
    private static string ProfilePath(string name) => Path.Combine(Sim.RepoRoot(), "profiles", name);
    private static DrumKit FixtureKit() => DrumKit.FromYargBinds(YargBindsImporter.Load(Sim.Fixture), Sim.Fixture, "DDRUM", 10);

    // Every GM drum note, strong, weak, released, repeated fast, and drum + cymbal of one colour together.
    private static readonly string Sequence = string.Join(' ',
        Enumerable.Range(35, 25).SelectMany(n => new[] { $"{n}:100@{n * 100}", $"{n}:0@{n * 100 + 15}", $"{n}:20@{n * 100 + 40}",
                                                        $"{n}:0@{n * 100 + 50}", $"{n}:90@{n * 100 + 60}", $"{n}:0@{n * 100 + 70}" })
        .Concat(["46:100@9000", "50:100@9000", "46:0@9015", "50:0@9015", "42:100@9300", "48:100@9301", "51:100@9302"]));

    private static string Run(IEnumerable<ActionBinding> actions) =>
        string.Join('\n', Sim.Play(new DrumProcessor(actions), Sequence).Select(o => $"{o.Action} {o.Note} {o.Velocity} {o.Result}"));

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    [Theory]
    [InlineData("ghwor-5lane.json")]
    [InlineData("ghwor-4lane.json")]
    public void ShippedProfiles_ProcessExactlyAsBefore(string file)
    {
        var p = Profile.Load(ProfilePath(file));
        Assert.Null(p.Layout);
        foreach (var kit in new[] { FixtureKit(), DrumKit.Load(p.DrumsPath) })
        {
            Assert.Equal(p.ActionsOf(kit), p.ProcessorActions(kit)); // same records, same order
            Assert.Equal(Run(p.ActionsOf(kit)), Run(p.ProcessorActions(kit)));
        }
    }

    [Fact]
    public void LoadingAndReadingLayouts_NeverWritesTheUserFiles()
    {
        string root = Sim.RepoRoot();
        var files = new[] { "profiles/ghwor-5lane.json", "profiles/ghwor-4lane.json", "drums/ddrum.json" }.Select(f => Path.Combine(root, f)).ToArray();
        var before = files.Select(Hash).ToArray();
        foreach (var f in files.Take(2))
        {
            var p = Profile.Load(f);
            var kit = DrumKit.Load(p.DrumsPath);
            _ = p.ProcessorActions(kit);
            _ = Layouts.Pending(p, kit);
            _ = Layouts.Suggest(kit, Layouts.Infer(p)!.Value);
        }
        Assert.Equal(before, files.Select(Hash).ToArray());
    }

    [Fact]
    public void Infer_FromGroupAndKeys()
    {
        Assert.Equal(LayoutId.FiveLane, Layouts.Infer(Profile.Load(ProfilePath("ghwor-5lane.json"))));
        Assert.Equal(LayoutId.FourLane, Layouts.Infer(Profile.Load(ProfilePath("ghwor-4lane.json"))));
        var pro = new Profile { Group = DrumGroup.FourLane, Keys = new() { ["FourLaneYellowDrum"] = "F", ["FourLaneYellowCymbal"] = "G" } };
        Assert.Equal(LayoutId.ProDrums, Layouts.Infer(pro));
        Assert.Null(Layouts.Infer(new Profile { Group = DrumGroup.Elite }));
        Assert.Equal(LayoutId.ProDrums, Layouts.Infer(new Profile { Group = DrumGroup.FourLane, Layout = LayoutId.ProDrums }));
    }

    private static Profile FourLanes(LayoutId? layout) => new()
    {
        Group = DrumGroup.FourLane,
        Layout = layout,
        Keys = new() { ["Kick"] = "Space", ["FourLaneRedDrum"] = "D", ["FourLaneYellowDrum"] = "F", ["FourLaneYellowCymbal"] = "F",
                       ["FourLaneBlueDrum"] = "J", ["FourLaneBlueCymbal"] = "J", ["FourLaneGreenDrum"] = "K", ["FourLaneGreenCymbal"] = "K" },
    };

    [Fact]
    public void FourLanes_FoldsCymbalsOnlyWhenTheLayoutIsWritten()
    {
        var kit = FixtureKit();
        var legacy = FourLanes(null).ProcessorActions(kit);
        var folded = FourLanes(LayoutId.FourLane).ProcessorActions(kit);

        Assert.Equal(9, legacy.Count); // the eight before, and the empty Star Power
        Assert.Equal(new HashSet<string> { "Kick", "FourLaneRedDrum", "FourLaneYellowDrum", "FourLaneBlueDrum", "FourLaneGreenDrum", "FourLaneStarPower" },
            folded.Select(a => a.Name).ToHashSet());
        var yellow = folded.Single(a => a.Name == "FourLaneYellowDrum");
        var expected = kit.Actions.Where(a => a.Name is "FourLaneYellowDrum" or "FourLaneYellowCymbal").SelectMany(a => a.Controls).Select(c => c.Note).Order();
        Assert.Equal(expected, yellow.Controls.Select(c => c.Note).Order());

        // Hi-hat (46) and yellow tom (50) together: two presses of F before, one press (and the lane gate) after.
        const string together = "46:100@0 50:100@0 46:0@15 50:0@15";
        var before = Sim.Play(new DrumProcessor(legacy), together);
        var after = Sim.Play(new DrumProcessor(folded), together);
        Assert.Equal(2, before.Hits());
        Assert.Equal(1, after.Hits("FourLaneYellowDrum"));
        Assert.Contains(after, o => o.Result == HitResult.ActionGate);

        // Pro Drums written explicitly: nothing folded.
        Assert.Equal(9, FourLanes(LayoutId.ProDrums).ProcessorActions(kit).Count);
    }

    [Fact]
    public void Pending_OnlyTheLayoutsOwnLanes()
    {
        var kit = FixtureKit();
        Assert.Empty(Layouts.Pending(Profile.Load(ProfilePath("ghwor-5lane.json")), kit));
        Assert.Empty(Layouts.Pending(Profile.Load(ProfilePath("ghwor-4lane.json")), kit));

        var empty = DrumKit.CreateEmpty("new");
        var five = new Profile { Group = DrumGroup.FiveLane, Layout = LayoutId.FiveLane, Keys = new() { ["Kick"] = "Space" } };
        var pending = Layouts.Pending(five, empty);
        Assert.Equal(["Kick", "Red", "Yellow cymbal", "Blue", "Orange cymbal", "Green"], pending.Select(x => x.Lane)); // nothing from Elite or FourLane, no Star Power
        Assert.All(pending, x => Assert.True(x.NoNote));
        Assert.False(pending.Single(x => x.Lane == "Kick").NoKey);

        // 4 Lanes: a cymbal note alone is enough for its lane, and cymbal keys are never asked for.
        var four = FourLanes(LayoutId.FourLane);
        var onlyCymbal = DrumKit.CreateEmpty("k");
        int i = onlyCymbal.Actions.FindIndex(a => a.Name == "FourLaneYellowCymbal");
        onlyCymbal.Actions[i] = onlyCymbal.Actions[i] with { Controls = [new ControlBinding(46, 35, null, 25, DebounceMode.Press)] };
        four.Keys.Remove("FourLaneYellowCymbal");
        var p4 = Layouts.Pending(four, onlyCymbal);
        Assert.DoesNotContain(p4, x => x.Lane == "Yellow");
        Assert.Equal(4, p4.Count); // Kick, Red, Blue, Green: no note
        Assert.All(p4, x => Assert.False(x.NoKey));

        // Pro Drums: each cymbal is its own lane and needs its own key.
        var pro = FourLanes(LayoutId.ProDrums);
        pro.Keys.Remove("FourLaneBlueCymbal");
        Assert.True(Layouts.Pending(pro, kit).Single().NoKey);
    }

    [Fact]
    public void Suggestions_OnlyEmptyActions_KitUntouched()
    {
        var full = FixtureKit();
        Assert.Empty(Layouts.Suggest(full, LayoutId.FiveLane));

        var kit = DrumKit.CreateEmpty("new");
        int red = kit.Actions.FindIndex(a => a.Name == "FiveLaneRedDrum");
        kit.Actions[red] = kit.Actions[red] with { Controls = [new ControlBinding(40, 35, null, 25, DebounceMode.Press)] };
        var before = kit.Actions.ToList();

        var s = Layouts.Suggest(kit, LayoutId.FiveLane);
        Assert.Equal(before, kit.Actions); // nothing applied
        Assert.DoesNotContain(s, x => x.Action == "FiveLaneRedDrum");
        Assert.DoesNotContain(s, x => x.Note == 40); // already bound in the group
        Assert.Equal(s.Count, s.Select(x => x.Note).Distinct().Count());
        Assert.Equal(["Kick", "FiveLaneYellowCymbal", "FiveLaneBlueDrum", "FiveLaneOrangeCymbal", "FiveLaneGreenDrum"], s.Select(x => x.Action).Distinct());
        Assert.DoesNotContain(s, x => x.Note == 44); // hi-hat pedal is never suggested

        // 4 Lanes suggests the cymbals too (they feed the lanes); Pro Drums the same actions.
        Assert.Equal(8, Layouts.Suggest(DrumKit.CreateEmpty("k"), LayoutId.FourLane).Select(x => x.Action).Distinct().Count());
    }

    [Fact]
    public void AcceptSuggestions_BindsEveryNote_OnlyInEmptyActions()
    {
        var kit = DrumKit.CreateEmpty("new");
        int red = kit.Actions.FindIndex(a => a.Name == "FiveLaneRedDrum");
        var mine = new ControlBinding(40, 35, null, 25, DebounceMode.Press);
        kit.Actions[red] = kit.Actions[red] with { Controls = [mine] };
        var s = Layouts.Suggest(kit, LayoutId.FiveLane);

        // Mapped since the suggestion was made: must stay as the user left it.
        int green = kit.Actions.FindIndex(a => a.Name == "FiveLaneGreenDrum");
        kit.Actions[green] = kit.Actions[green] with { Controls = [mine with { Note = 60 }] };
        Layouts.AcceptSuggestions(kit, [.. s, new Suggestion("FiveLaneRedDrum", 38)]);

        var notes = kit.Actions.ToDictionary(a => a.Name, a => a.Controls.Select(c => c.Note).ToArray());
        Assert.Equal([40], notes["FiveLaneRedDrum"]);
        Assert.Equal([60], notes["FiveLaneGreenDrum"]);
        Assert.Equal([49, 57, 51, 59, 53], notes["FiveLaneOrangeCymbal"]); // every suggested note, in order
        Assert.Equal([36, 35], notes["Kick"]);
        var added = kit.Actions.Single(a => a.Name == "FiveLaneOrangeCymbal").Controls[0];
        Assert.Equal(new ControlBinding(49, 20, null, 25, DebounceMode.Press), added); // a new note's filters
        Assert.Empty(Layouts.Pending(new Profile { Group = DrumGroup.FiveLane, Keys = Layouts.FiveLane.Keys.ToDictionary() }, kit));
    }

    [Fact]
    public void SaveAs_WritesANewFile_NeverOverwrites()
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string src = Path.Combine(dir, "a.json"), copy = Path.Combine(dir, "b.json");
            File.Copy(ProfilePath("ghwor-5lane.json"), src);
            var p = Profile.Load(src);
            p.Name = "b";
            p.SaveAs(copy);
            Assert.Equal(Path.GetFullPath(copy), p.FilePath);
            Assert.Equal("b", Profile.Load(copy).Name);
            Assert.Null(Profile.Load(copy).Layout); // an older profile stays without layout
            Assert.Equal(File.ReadAllText(ProfilePath("ghwor-5lane.json")), File.ReadAllText(src));
            Assert.Throws<IOException>(() => Profile.Load(src).SaveAs(copy));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void CreateEmpty_HasEveryImportedActionAndNoNotes()
    {
        var empty = DrumKit.CreateEmpty("new");
        Assert.Equal(FixtureKit().Actions.Select(a => (a.Name, a.Group)), empty.Actions.Select(a => (a.Name, a.Group)));
        Assert.All(empty.Actions, a => Assert.Empty(a.Controls));
        Assert.Null(empty.Device);
        Assert.Null(empty.Channel);
    }

    [Fact]
    public void Save_WritesLayoutOnlyWhenSet_AndRejectsAWrongGroup()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"profiles-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string legacy = Path.Combine(dir, "old.json");
            File.Copy(ProfilePath("ghwor-4lane.json"), legacy);
            Profile.Load(legacy).Save();
            Assert.DoesNotContain("layout", File.ReadAllText(legacy), StringComparison.OrdinalIgnoreCase);
            Assert.Null(Profile.Load(legacy).Layout);

            string pro = Path.Combine(dir, "pro.json");
            File.WriteAllText(pro, """{ "name": "Pro", "drums": "x.json", "group": "FourLane", "layout": "ProDrums", "keys": {} }""");
            var p = Profile.Load(pro);
            Assert.Equal(LayoutId.ProDrums, p.Layout);
            p.Save();
            Assert.Contains("\"layout\": \"ProDrums\"", File.ReadAllText(pro));

            string wrong = Path.Combine(dir, "wrong.json");
            File.WriteAllText(wrong, """{ "name": "W", "drums": "x.json", "group": "FiveLane", "layout": "FourLane", "keys": {} }""");
            Assert.Throws<InvalidDataException>(() => Profile.Load(wrong));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Layouts_DataIsConsistent()
    {
        var kit = FixtureKit();
        foreach (var l in Layouts.All)
        {
            var names = kit.Actions.ForGroup(l.Group).Select(a => a.Name).ToHashSet();
            Assert.All(l.Lanes.SelectMany(x => x.Actions), a => Assert.Contains(a, names));
            Assert.Equal(names.Count, l.Lanes.SelectMany(x => x.Actions).Distinct().Count()); // every group action in exactly one lane
            // An available mode has a default key for every lane; one that is not has none (no invented keys).
            Assert.Equal(l.Available ? l.Lanes.Select(x => x.Actions[0]) : [], l.Keys.Keys);
            Assert.Equal(l.Franchise == "Rock Band" ? "Overdrive" : "Star Power", l.Lanes.Single(x => x.Optional).Name);
        }
    }
}
