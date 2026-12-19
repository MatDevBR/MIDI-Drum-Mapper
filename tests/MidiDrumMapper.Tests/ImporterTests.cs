using System.Security.Cryptography;
using MidiDrumMapper.Core;

namespace MidiDrumMapper.Tests;

public class ImporterTests
{
    private static ActionBinding Get(IReadOnlyList<ActionBinding> a, string name) => a.Single(x => x.Name == name);
    private static int[] Notes(IReadOnlyList<ActionBinding> a, string name) => Get(a, name).Controls.Select(c => c.Note).ToArray();

    [Fact]
    public void FiveLane_PreservesMappingAndParameters()
    {
        var a = YargBindsImporter.Load(Sim.Fixture).Actions.ForGroup(DrumGroup.FiveLane);
        Assert.Equal(new[] { 38 }, Notes(a, "FiveLaneRedDrum"));
        Assert.Equal(new[] { 46, 44 }, Notes(a, "FiveLaneYellowCymbal"));
        Assert.Equal(new[] { 47 }, Notes(a, "FiveLaneBlueDrum"));
        Assert.Equal(new[] { 51 }, Notes(a, "FiveLaneOrangeCymbal"));
        Assert.Equal(new[] { 43 }, Notes(a, "FiveLaneGreenDrum"));
        Assert.Equal(new[] { 36 }, Notes(a, "Kick"));

        var red = Get(a, "FiveLaneRedDrum").Controls[0];
        Assert.Equal(35, red.MinVelocity);
        Assert.Equal("0,2755905", red.YargPressPoint);
        Assert.Equal(25, red.DebounceMs);
        Assert.Equal(DebounceMode.Press, red.Mode);

        var kick = Get(a, "Kick").Controls[0];
        Assert.Equal(1, kick.MinVelocity);
        Assert.Equal(YargBindsImporter.DefaultControlDebounceMs, kick.DebounceMs); // omitted in the file
    }

    [Fact]
    public void FourLane_PreservesMapping()
    {
        var a = YargBindsImporter.Load(Sim.Fixture).Actions.ForGroup(DrumGroup.FourLane);
        Assert.Equal(new[] { 50 }, Notes(a, "FourLaneYellowDrum"));
        Assert.Equal(new[] { 46, 42 }, Notes(a, "FourLaneYellowCymbal"));
        Assert.Equal(new[] { 49 }, Notes(a, "FourLaneGreenCymbal"));
        Assert.Equal(37, Get(a, "FourLaneYellowDrum").Controls[0].MinVelocity); // "36/127" in float needs 37
        Assert.Equal(36, Get(a, "FourLaneYellowCymbal").Controls[1].MinVelocity);
    }

    [Fact]
    public void Groups_AreNotMixed()
    {
        var set = YargBindsImporter.Load(Sim.Fixture);
        Assert.All(set.Actions.ForGroup(DrumGroup.FiveLane), a => Assert.True(a.Name == "Kick" || a.Name.StartsWith("FiveLane")));
        Assert.All(set.Actions.ForGroup(DrumGroup.FourLane), a => Assert.True(a.Name == "Kick" || a.Name.StartsWith("FourLane")));
        Assert.All(set.Actions.ForGroup(DrumGroup.Elite), a => Assert.False(a.Name.StartsWith("FourLane") || a.Name.StartsWith("FiveLane")));
        Assert.Equal(6, set.Actions.ForGroup(DrumGroup.FiveLane).Count);
        Assert.Equal(8, set.Actions.ForGroup(DrumGroup.FourLane).Count);
        Assert.Equal(13, set.Actions.ForGroup(DrumGroup.Elite).Count);
    }

    [Fact]
    public void Elite_EmptyActionsAreReported()
    {
        var elite = YargBindsImporter.Load(Sim.Fixture).Actions.ForGroup(DrumGroup.Elite);
        Assert.Equal(new[] { "Kick", "ClosedHiHat", "OpenHiHat" }, elite.Where(a => a.Controls.Count > 0).Select(a => a.Name));
        Assert.Equal(10, elite.Count(a => a.Controls.Count == 0));
    }

    [Theory]
    [InlineData("0,2755905")]
    [InlineData("0.2755905")]
    [InlineData(" 0,2755905 ")]
    public void CommaAndDot_ParseTheSame(string s) => Assert.Equal(0.2755905f, YargBindsImporter.ParseFloat(s));

    [Fact]
    public void OmittedParameters_GetYargDefaults()
    {
        var set = YargBindsImporter.Parse("""
            { "Version": 4, "Bindings": { "EliteDrums.FiveLaneRedDrum": { "Parameters": {},
              "Controls": [ { "SourceLayout": "MidiDevice", "ControlName": "note038" } ] } } }
            """);
        var a = set.Actions.Single();
        var c = a.Controls.Single();
        Assert.Equal(5, a.DebounceMs);
        Assert.Equal(5, c.DebounceMs);
        Assert.Equal(1, c.MinVelocity);
        Assert.Equal(DebounceMode.Press, c.Mode);
    }

    [Fact]
    public void ExplicitDebounceModeAndActionDebounce_AreRead()
    {
        var a = YargBindsImporter.Parse("""
            { "Version": 4, "Bindings": { "Drums.Kick": { "Parameters": { "DebounceThreshold": "12" },
              "Controls": [ { "SourceLayout": "MidiDevice", "ControlName": "note036", "Parameters": { "DebounceMode": "PressAndRelease" } } ] } } }
            """).Actions.Single();
        Assert.Equal(12, a.DebounceMs);
        Assert.Equal(DebounceMode.PressAndRelease, a.Controls[0].Mode);
    }

    [Fact]
    public void UnsupportedControlsAndLayouts_AreSkippedWithWarning()
    {
        var set = YargBindsImporter.Parse("""
            { "Version": 4, "Bindings": { "Drums.Kick": { "Controls": [
              { "SourceLayout": "MidiDevice", "ControlName": "cc004" },
              { "SourceLayout": "Keyboard", "ControlName": "space" } ] } } }
            """);
        Assert.Empty(set.Actions.Single().Controls);
        Assert.Equal(2, set.Warnings.Count);
    }

    [Fact]
    public void UnsupportedVersion_Throws()
    {
        Assert.Throws<InvalidDataException>(() => YargBindsImporter.Parse("""{ "Version": 5, "Bindings": {} }"""));
    }

    [Fact]
    public void Import_NeverModifiesTheFile()
    {
        byte[] before = SHA256.HashData(File.ReadAllBytes(Sim.Fixture));
        var time = File.GetLastWriteTimeUtc(Sim.Fixture);
        YargBindsImporter.Load(Sim.Fixture);
        Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(Sim.Fixture)));
        Assert.Equal(time, File.GetLastWriteTimeUtc(Sim.Fixture));
    }
}
