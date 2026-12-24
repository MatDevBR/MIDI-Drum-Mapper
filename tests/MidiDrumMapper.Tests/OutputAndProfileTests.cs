using MidiDrumMapper.Core;

namespace MidiDrumMapper.Tests;

public class KeySchedulerTests
{
    private const ushort D = 0x20, F = 0x21;

    [Fact]
    public void HoldOfOneKey_DoesNotBlockAnother()
    {
        var s = new KeyScheduler();
        Assert.True(s.Press(D, 0, 25));
        Assert.True(s.Press(F, 1, 25));
        var due = new List<ushort>();
        s.TakeDue(24.9, due);
        Assert.Empty(due);
        s.TakeDue(25, due);
        Assert.Equal(new[] { D }, due);
        due.Clear();
        s.TakeDue(26, due);
        Assert.Equal(new[] { F }, due);
    }

    [Fact]
    public void SameKeyWhileHeld_IsMergedAndExtended()
    {
        var s = new KeyScheduler();
        Assert.True(s.Press(F, 0, 25));
        Assert.False(s.Press(F, 10, 25)); // conflict: no second key down
        Assert.Equal(35, s.NextDeadline);
        var due = new List<ushort>();
        s.TakeDue(25, due);
        Assert.Empty(due);
        s.TakeDue(35, due);
        Assert.Equal(new[] { F }, due);
        Assert.True(s.Press(F, 40, 25)); // released, so a new press goes through
    }

    [Fact]
    public void ReleaseAll_LeavesNoKeyDown()
    {
        var s = new KeyScheduler();
        int downs = 0;
        foreach (var (k, t) in new[] { (D, 0.0), (F, 1.0), (D, 2.0), ((ushort)0x39, 3.0) })
            if (s.Press(k, t, 1000)) downs++;
        var ups = new List<ushort>();
        s.ReleaseAll(ups);
        Assert.Equal(downs, ups.Count);
        Assert.Equal(0, s.HeldCount);
        Assert.Null(s.NextDeadline);
    }
}

public class ProfileTests
{
    // The shipped profiles and drums/ddrum.json are edited by the user through the window, so tests check them
    // against a kit imported from the fixture, never against their current contents.
    private static Profile LoadProfile(string name) => Profile.Load(Path.Combine(Sim.RepoRoot(), "profiles", name));
    private static DrumKit FixtureKit() => DrumKit.FromYargBinds(YargBindsImporter.Load(Sim.Fixture), Sim.Fixture, "DDRUM", 10);

    [Theory]
    [InlineData("ghwor-5lane.json", 7)]
    [InlineData("ghwor-4lane.json", 9)]
    public void ShippedProfiles_KeysMatchTheirGroup(string file, int actionCount)
    {
        var p = LoadProfile(file);
        var actions = p.ActionsOf(FixtureKit());
        Assert.Equal(actionCount, actions.Count);
        Assert.EndsWith(Path.Combine("drums", "ddrum.json"), p.DrumsPath);
    }

    [Fact]
    public void UnknownActionInKeys_IsAnError()
    {
        var p = new Profile { Group = DrumGroup.FiveLane, Keys = new() { ["FourLaneRedDrum"] = "D" } };
        Assert.Throws<InvalidDataException>(() => p.ActionsOf(FixtureKit()));
    }
}

public class DrumKitTests
{
    private static IEnumerable<(string, DrumGroup?, long, ControlBinding)> Flat(DrumKit kit) =>
        kit.Actions.SelectMany(a => a.Controls.Select(c => (a.Name, a.Group, a.DebounceMs, c)));

    [Fact]
    public void Import_KeepsAllGroups_AndSaveLoadRoundTrips()
    {
        var kit = DrumKit.FromYargBinds(YargBindsImporter.Load(Sim.Fixture), Sim.Fixture, "DDRUM", 10);
        Assert.Equal(27, kit.Actions.Count); // Kick + 12 Elite + 7 four-lane + 5 five-lane + 2 Star Power
        string path = Path.Combine(Path.GetTempPath(), $"kit-{Guid.NewGuid():N}.json");
        try
        {
            kit.Save(path);
            Assert.False(File.Exists(path + ".tmp"));
            var loaded = DrumKit.Load(path);
            Assert.Equal(10, loaded.Channel);
            Assert.Equal("DDRUM", loaded.Device);
            Assert.Equal(kit.Actions.Select(a => (a.Name, a.Group, a.Controls.Count)), loaded.Actions.Select(a => (a.Name, a.Group, a.Controls.Count)));
            Assert.Equal(Flat(kit), Flat(loaded));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Load_RejectsOutOfRangeValues()
    {
        string path = Path.Combine(Path.GetTempPath(), $"kit-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """{ "actions": [ { "name": "Kick", "debounceMs": 5, "controls": [ { "note": 36, "minVelocity": 0, "debounceMs": 5, "mode": "Press" } ] } ] }""");
            Assert.Throws<InvalidDataException>(() => DrumKit.Load(path));
        }
        finally { File.Delete(path); }
    }
}

public class StatsTests
{
    [Fact]
    public void Reset_ZeroesCountersAndLatency()
    {
        var s = new Stats();
        s.Count(HitResult.Hit);
        s.Count(HitResult.Debounced);
        Interlocked.Increment(ref s.SendFailures);
        s.AddLatency(1000);
        Assert.NotEqual("n/a", s.LatencyText());

        s.Reset();

        Assert.Equal(0, s.Hits + s.Debounced + s.SendFailures);
        Assert.Equal("n/a", s.LatencyText());
    }
}
