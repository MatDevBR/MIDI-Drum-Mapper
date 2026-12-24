using MidiDrumMapper.Core;

namespace MidiDrumMapper.Tests;

/// <summary>The modes by franchise: default keys, the usual pads per lane, Star Power, and two profiles on one kit.</summary>
public class ModeTests
{
    private static Profile New(LayoutId id) => new()
    {
        Name = Layouts.Get(id).Name, Group = Layouts.Get(id).Group, Layout = id, Drums = "../drums/kit.json", Keys = Layouts.Get(id).Keys.ToDictionary(),
    };

    private static ControlBinding Tuned(int note, int min, long debounce) => new(note, min, null, debounce, DebounceMode.Press);

    private static void Bind(DrumKit kit, string action, params ControlBinding[] notes)
    {
        int i = kit.Actions.FindIndex(a => a.Name == action);
        kit.Actions[i] = kit.Actions[i] with { Controls = notes };
    }

    private static string Run(Profile p, DrumKit kit, string sequence) =>
        string.Join('\n', Sim.Play(new DrumProcessor(p.ProcessorActions(kit)), sequence).Select(o => $"{o.Action} {o.Note} {o.Velocity} {o.Result}"));

    // Every GM drum note strong, weak and repeated fast, then drum + cymbal of one colour together.
    private static readonly string Sequence = string.Join(' ',
        Enumerable.Range(35, 25).SelectMany(n => new[] { $"{n}:100@{n * 100}", $"{n}:0@{n * 100 + 15}", $"{n}:25@{n * 100 + 40}", $"{n}:0@{n * 100 + 50}" })
        .Concat(["46:100@9000", "48:100@9001", "46:0@9015", "48:0@9016", "45:100@9100", "51:100@9101"]));

    [Theory]
    [InlineData(LayoutId.FiveLane, "Guitar Hero — 5 Lanes", "Kick=Space Red=D Yellow cymbal=F Blue=J Orange cymbal=K Green=L Star Power=Backspace")]
    [InlineData(LayoutId.FourLane, "Guitar Hero — 4 Lanes", "Kick=Space Red=D Yellow=F Blue=J Green=K Star Power=Backspace")]
    [InlineData(LayoutId.RockBandFourLane, "Rock Band — 4 Lanes", "Kick=Space Red=D Yellow=F Blue=J Green=K Overdrive=Backspace")]
    [InlineData(LayoutId.ProDrums, "Rock Band — Pro Drums", "Kick= Red= Yellow drum= Blue drum= Green drum= Yellow cymbal= Blue cymbal= Green cymbal= Overdrive=")]
    public void DefaultKeys(LayoutId id, string name, string keys)
    {
        var l = Layouts.Get(id);
        Assert.Equal(name, l.Name);
        Assert.Equal(keys, string.Join(' ', l.Lanes.Select(x => $"{x.Name}={l.Keys.GetValueOrDefault(x.Actions[0], "")}")));
        Assert.Equal(id != LayoutId.ProDrums, l.Available);
        Assert.Equal(name, Setup.FileName(name)); // also a file name
    }

    [Fact]
    public void GuitarHeroAndRockBandFourLanes_PlayTheSame()
    {
        var kit = DrumKit.CreateEmpty("k");
        Layouts.AcceptSuggestions(kit, Layouts.Suggest(kit, LayoutId.FourLane));
        kit.Link([55], "FourLaneStarPower");
        Assert.Equal(New(LayoutId.FourLane).Keys, New(LayoutId.RockBandFourLane).Keys);
        string gh = Run(New(LayoutId.FourLane), kit, Sequence);
        Assert.Equal(gh, Run(New(LayoutId.RockBandFourLane), kit, Sequence));
        Assert.Contains("FourLaneYellowDrum 48 100 ActionGate", gh); // hi-hat and tom 1 together: one press of yellow
        Assert.Contains("FourLaneStarPower 55 100 Hit", gh);
    }

    [Theory]
    [InlineData(LayoutId.FiveLane, "Kick:Kick Red:Snare Yellow cymbal:HiHat Blue:Tom1,Tom2 Orange cymbal:Crash,Ride Green:FloorTom Star Power:")]
    [InlineData(LayoutId.FourLane, "Kick:Kick Red:Snare Yellow:HiHat,Tom1 Blue:Ride,Tom2 Green:Crash,FloorTom Star Power:")]
    [InlineData(LayoutId.RockBandFourLane, "Kick:Kick Red:Snare Yellow:HiHat,Tom1 Blue:Ride,Tom2 Green:Crash,FloorTom Overdrive:")]
    public void UsualPadsPerLane(LayoutId id, string expected) =>
        Assert.Equal(expected, string.Join(' ', Layouts.Get(id).Lanes.Select(l => $"{l.Name}:{string.Join(',', Layouts.Pieces(l))}")));

    [Fact]
    public void Suggest_EmptyKit_GeneralMidiAsBefore()
    {
        static string All(LayoutId id) => string.Join(' ', Layouts.Suggest(DrumKit.CreateEmpty("k"), id).GroupBy(s => s.Action)
            .Select(g => $"{g.Key}={string.Join(',', g.Select(s => s.Note))}"));
        Assert.Equal("Kick=36,35 FiveLaneRedDrum=38,40 FiveLaneYellowCymbal=42,46 FiveLaneBlueDrum=48,50,45,47 FiveLaneOrangeCymbal=49,57,51,59,53 FiveLaneGreenDrum=43,41",
            All(LayoutId.FiveLane));
        Assert.Equal("Kick=36,35 FourLaneRedDrum=38,40 FourLaneYellowDrum=48,50 FourLaneYellowCymbal=42,46 FourLaneBlueDrum=45,47 FourLaneBlueCymbal=51,59,53 "
            + "FourLaneGreenDrum=43,41 FourLaneGreenCymbal=49,57", All(LayoutId.RockBandFourLane));
        Assert.DoesNotContain(Layouts.Suggest(DrumKit.CreateEmpty("k"), LayoutId.FiveLane), s => s.FromKit);
    }

    [Fact]
    public void Suggest_ConfirmedZonesBeatGeneralMidi()
    {
        var kit = DrumKit.CreateEmpty("k");
        kit.AddZone((int)PadPiece.Snare, 60);
        kit.AddZone((int)PadPiece.Tom1, 38); // General MIDI calls 38 a snare; this kit says tom 1
        kit.CreatePad("China", PadKind.Cymbal, 57);
        var s = Layouts.Suggest(kit, LayoutId.FourLane);
        Assert.Equal([new Suggestion("FourLaneRedDrum", 60, true)], s.Where(x => x.Action == "FourLaneRedDrum"));
        Assert.Equal([new Suggestion("FourLaneYellowDrum", 38, true)], s.Where(x => x.Action == "FourLaneYellowDrum"));
        Assert.Equal([new Suggestion("FourLaneGreenCymbal", 49)], s.Where(x => x.Action == "FourLaneGreenCymbal")); // 57 is the china
    }

    [Fact]
    public void Suggest_LearnsFromTheOtherMode_AndKeepsTheFilters()
    {
        var kit = DrumKit.CreateEmpty("k");
        Bind(kit, "FiveLaneRedDrum", Tuned(60, 44, 31));
        Bind(kit, "FiveLaneBlueDrum", Tuned(61, 50, 30), Tuned(62, 50, 30)); // both toms, not General MIDI: which is which is unknown
        Bind(kit, "FiveLaneOrangeCymbal", Tuned(49, 41, 33), Tuned(51, 42, 34));
        var s = Layouts.Suggest(kit, LayoutId.FourLane);
        Assert.Equal([new Suggestion("FourLaneRedDrum", 60, true)], s.Where(x => x.Action == "FourLaneRedDrum"));
        Assert.DoesNotContain(s, x => x.Action is "FourLaneYellowDrum" or "FourLaneBlueDrum");
        Layouts.AcceptSuggestions(kit, s);
        ControlBinding[] Of(string action) => [.. kit.Actions.Single(a => a.Name == action).Controls];
        Assert.Equal([Tuned(60, 44, 31)], Of("FourLaneRedDrum"));
        Assert.Equal([Tuned(49, 41, 33), Setup.NewNote(57)], Of("FourLaneGreenCymbal"));
        Assert.Equal(Tuned(51, 42, 34), Of("FourLaneBlueCymbal")[0]);
        // The lanes whose drum has no note still play their cymbal, so nothing is pending.
        Assert.Empty(Layouts.Pending(New(LayoutId.RockBandFourLane), kit));

        // And back: 4 lanes tell the toms apart, so 5 lanes gets both.
        var four = DrumKit.CreateEmpty("k");
        Bind(four, "FourLaneYellowDrum", Tuned(61, 50, 30));
        Bind(four, "FourLaneBlueDrum", Tuned(62, 51, 30));
        Assert.Equal([new Suggestion("FiveLaneBlueDrum", 61, true), new Suggestion("FiveLaneBlueDrum", 62, true)],
            Layouts.Suggest(four, LayoutId.FiveLane).Where(x => x.Action == "FiveLaneBlueDrum"));
    }

    [Fact]
    public void Suggest_SkipsANoteAnotherPadUses()
    {
        var kit = DrumKit.CreateEmpty("k");
        Bind(kit, "FiveLaneGreenDrum", Tuned(49, 35, 25)); // the floor tom sends 49 on this kit
        Bind(kit, "FiveLaneStarPower", Tuned(57, 35, 25)); // says nothing about the pad
        var s = Layouts.Suggest(kit, LayoutId.FourLane);
        Assert.Equal([new Suggestion("FourLaneGreenDrum", 49, true), new Suggestion("FourLaneGreenCymbal", 57)], s.Where(x => x.Action.Contains("Green")));
    }

    [Fact]
    public void StarPower_IsOptional_AndPlaysOnlyInItsOwnMode()
    {
        var kit = DrumKit.CreateEmpty("k");
        foreach (var l in Layouts.All) Assert.DoesNotContain(Layouts.Suggest(kit, l.Id), s => s.Action.Contains("StarPower"));
        Layouts.AcceptSuggestions(kit, Layouts.Suggest(kit, LayoutId.FiveLane));
        var five = New(LayoutId.FiveLane);
        five.Keys["FiveLaneStarPower"] = "";
        Assert.Empty(Layouts.Pending(five, kit)); // neither note nor key: still ready to play

        kit.Unlink([49], ["FiveLaneOrangeCymbal"]); // moved to Star Power in 5 lanes
        kit.Link([49], "FiveLaneStarPower");
        Layouts.AcceptSuggestions(kit, Layouts.Suggest(kit, LayoutId.FourLane));
        Assert.Equal("FiveLaneStarPower 49 100 Hit", Run(five, kit, "49:100@0"));
        Assert.Equal("FourLaneGreenDrum 49 100 Hit", Run(New(LayoutId.FourLane), kit, "49:100@0"));
    }

    [Fact]
    public void OlderKit_OpensWithStarPower_AndItsFileStaysTheSame()
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "drums"));
            Directory.CreateDirectory(Path.Combine(dir, "profiles"));
            string path = Path.Combine(dir, "drums", "kit.json");
            File.Copy(Path.Combine(Sim.Fixtures, "drums", "sample-kit.json"), path);
            byte[] before = File.ReadAllBytes(path);
            Assert.DoesNotContain("StarPower", File.ReadAllText(path));
            foreach (var id in new[] { LayoutId.FiveLane, LayoutId.FourLane, LayoutId.RockBandFourLane })
            {
                string file = Path.Combine(dir, "profiles", $"{id}.json");
                New(id).SaveAs(file);
                var p = Profile.Load(file);
                Assert.Equal(id, p.Layout);
                var kit = DrumKit.Load(p.DrumsPath);
                Assert.Single(p.ProcessorActions(kit), a => a.Name.EndsWith("StarPower") && a.Controls.Count == 0);
                Assert.Empty(Layouts.Pending(p, kit));
            }
            Assert.Equal(before, File.ReadAllBytes(path));
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>One mode set up, calibrated and saved; then the other on the same kit, everything changed. Kick is shared
    /// by design, so it is left alone.</summary>
    [Theory]
    [InlineData(LayoutId.FiveLane, LayoutId.FourLane)]
    [InlineData(LayoutId.FiveLane, LayoutId.RockBandFourLane)]
    [InlineData(LayoutId.FourLane, LayoutId.FiveLane)]
    [InlineData(LayoutId.RockBandFourLane, LayoutId.FiveLane)]
    public void TwoModesOnOneKit_NeitherChangesTheOther(LayoutId first, LayoutId second)
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var kit = DrumKit.CreateEmpty("kit");
            string a = Setup.Create(dir, kit, "kit", New(first), "first");
            var firstProfile = Profile.Load(a);
            Layouts.AcceptSuggestions(kit, Layouts.Suggest(kit, first));
            string crash = first == LayoutId.FiveLane ? "FiveLaneOrangeCymbal" : "FourLaneGreenCymbal";
            string red = first == LayoutId.FiveLane ? "FiveLaneRedDrum" : "FourLaneRedDrum";
            Bind(kit, red, Tuned(38, 44, 31), Tuned(40, 60, 40));
            kit.Link([55], first == LayoutId.FiveLane ? "FiveLaneStarPower" : "FourLaneStarPower");
            kit.Save(firstProfile.DrumsPath);
            byte[] file = File.ReadAllBytes(a);
            var actions = kit.Actions.ForGroup(firstProfile.Group).ToDictionary(x => x.Name, x => x.Controls.ToArray());
            string played = Run(firstProfile, kit, Sequence);

            string b = Path.Combine(dir, "profiles", "second.json");
            var p2 = New(second);
            p2.HoldMs = 60;
            foreach (var key in p2.Keys.Keys.ToList()) p2.Keys[key] = "A";
            p2.SaveAs(b);
            kit = DrumKit.Load(p2.DrumsPath);
            Assert.NotEmpty(Layouts.Pending(p2, kit)); // its lanes start empty: nothing linked on its own
            Layouts.AcceptSuggestions(kit, Layouts.Suggest(kit, second));
            Assert.Empty(Layouts.Pending(p2, kit));
            string red2 = second == LayoutId.FiveLane ? "FiveLaneRedDrum" : "FourLaneRedDrum";
            Assert.Equal([Tuned(38, 44, 31), Tuned(40, 60, 40)], kit.Actions.Single(x => x.Name == red2).Controls); // calibration carried over
            Bind(kit, red2, Tuned(38, 90, 150), Tuned(70, 1, 0));
            var lanes = Layouts.Get(second).Lanes.SelectMany(l => l.Actions).ToList();
            kit.Unlink([49, 42], lanes);
            kit.Link([49], lanes[^1]); // crash to Star Power
            kit.Save(p2.DrumsPath);
            p2.Save();

            Assert.Equal(file, File.ReadAllBytes(a));
            var again = Profile.Load(a);
            kit = DrumKit.Load(again.DrumsPath);
            foreach (var x in kit.Actions.ForGroup(again.Group)) Assert.Equal(actions[x.Name], x.Controls);
            Assert.Contains(kit.Actions.Single(x => x.Name == crash).Controls, c => c.Note == 49);
            Assert.Equal(played, Run(again, kit, Sequence));
        }
        finally { Directory.Delete(dir, true); }
    }
}
