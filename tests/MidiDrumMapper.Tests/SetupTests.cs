using MidiDrumMapper.Core;

namespace MidiDrumMapper.Tests;

public class SetupTests
{
    [Fact]
    public void NewNoteDefaults_DecideHitsAsDocumented()
    {
        var kit = DrumKit.CreateEmpty("Test");
        kit.Link([38], "FiveLaneRedDrum");
        string Results(string seq) => string.Join(' ', Sim.Play(new DrumProcessor(kit.Actions), seq).Select(o => o.Result));
        Assert.Equal("BelowVelocity Release Hit", Results("38:19@0 38:0@5 38:20@100"));
        Assert.Equal("Hit Release Debounced", Results("38:90@0 38:0@5 38:90@24"));
        Assert.Equal("Hit Release Hit", Results("38:90@0 38:0@5 38:90@25"));
    }

    [Fact]
    public void FileName_AndFreeName()
    {
        Assert.Equal("Guitar Hero - Warriors of Rock", Setup.FileName("Guitar Hero: Warriors of Rock"));
        Assert.Equal("ab", Setup.FileName(" a/b? "));
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Assert.Equal("Kit", Setup.FreeName(dir, "Kit"));
            File.WriteAllText(Path.Combine(dir, "Kit.json"), "{}");
            File.WriteAllText(Path.Combine(dir, "Kit 2.json"), "{}");
            Assert.Equal("Kit 3", Setup.FreeName(dir, "Kit"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void KeyName_ParsesBackAsConsoleKey()
    {
        Assert.Equal("Space", Setup.KeyName(0x20));
        Assert.Equal("D", Setup.KeyName('D'));
        Assert.Equal("D0", Setup.KeyName('0'));
        Assert.Equal("F5", Setup.KeyName(0x74));
        Assert.Null(Setup.KeyName(0x10)); // Shift
        Assert.Null(Setup.KeyName(0x11)); // Ctrl
    }

    [Fact]
    public void Create_WritesKitAndProfile_NeverOverwrites()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var p = new Profile { Name = "Game", Group = DrumGroup.FiveLane, Layout = LayoutId.FiveLane, Keys = new() { ["Kick"] = "Space" } };
            string path = Setup.Create(root, DrumKit.CreateEmpty("DDRUM"), "DDRUM", p, "Game");
            var loaded = Profile.Load(path);
            Assert.Equal("../drums/DDRUM.json", loaded.Drums);
            Assert.Equal(Path.Combine(root, "drums", "DDRUM.json"), loaded.DrumsPath);
            Assert.Equal("DDRUM", DrumKit.Load(loaded.DrumsPath).Name);

            byte[] before = File.ReadAllBytes(loaded.DrumsPath);
            Assert.Throws<InvalidOperationException>(() => Setup.Create(root, DrumKit.CreateEmpty("Other"), "DDRUM", p, "Game 2"));
            Assert.Throws<InvalidOperationException>(() => Setup.Create(root, DrumKit.CreateEmpty("Other"), "Other", p, "Game"));
            Assert.Equal(before, File.ReadAllBytes(loaded.DrumsPath));
            Assert.False(File.Exists(Path.Combine(root, "drums", "Other.json"))); // checked before anything is written
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void TestedLanes_OnlyRealHitsOnBoundNotes()
    {
        var kit = DrumKit.CreateEmpty("Test");
        Layouts.AcceptSuggestions(kit, Layouts.Suggest(kit, LayoutId.FiveLane));
        var p = new Profile { Group = DrumGroup.FiveLane, Layout = LayoutId.FiveLane };
        Assert.Empty(Setup.TestedLanes(p, kit, new HashSet<(string, int)>())); // accepted is not tested

        kit.Link([49], "FiveLaneStarPower"); // optional: a hit there is not part of the test
        var hits = new HashSet<(string, int)> { ("FiveLaneStarPower", 49), ("Kick", 36), ("FiveLaneRedDrum", 40), ("FiveLaneBlueDrum", 99) };
        Assert.Equal(["Kick", "Red"], Setup.TestedLanes(p, kit, hits)); // 99 is not bound in Blue

        kit.Unlink([40], ["FiveLaneRedDrum"]);
        Assert.Equal(["Kick"], Setup.TestedLanes(p, kit, hits)); // the hit note left the lane
    }

    [Fact]
    public void TestedLanes_FourLanesCymbalHitCountsForItsLane()
    {
        var kit = DrumKit.CreateEmpty("Test");
        kit.Link([42], "FourLaneYellowCymbal");
        var p = new Profile { Group = DrumGroup.FourLane, Layout = LayoutId.FourLane };
        // An explicit 4 Lanes profile reports a cymbal note on the drum action (Layouts.Merge).
        Assert.Equal(["Yellow"], Setup.TestedLanes(p, kit, new HashSet<(string, int)> { ("FourLaneYellowDrum", 42) }));
    }
}
