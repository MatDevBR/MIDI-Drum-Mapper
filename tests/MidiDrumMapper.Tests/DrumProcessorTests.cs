using MidiDrumMapper.Core;

namespace MidiDrumMapper.Tests;

public class DrumProcessorTests
{
    private static DrumProcessor Single(string pressPoint, long debounce = 25, long actionDebounce = 5) =>
        new([new ActionBinding("Pad", null, actionDebounce,
            [new ControlBinding(38, Velocity.MinVelocity(YargBindsImporter.ParseFloat(pressPoint)), pressPoint, debounce, DebounceMode.Press)])]);

    [Fact]
    public void HitFollowedByVelocityZero_IsOneHit()
    {
        var o = Sim.Play(Sim.FiveLane(), "38:75@0 38:0@12");
        Assert.Equal(1, o.Hits("FiveLaneRedDrum"));
        Assert.Equal(HitResult.Release, o[1].Result);
    }

    [Fact]
    public void BelowThreshold_IsDropped()
    {
        var o = Sim.Play(Sim.FiveLane(), "38:34@0 38:0@5");
        Assert.Equal(0, o.Hits());
        Assert.Equal(HitResult.BelowVelocity, o[0].Result);
    }

    // Same float comparison as YARG: (float)v/127 >= PressPoint.
    [Theory]
    [InlineData("0,2755905", 34, 35)]
    [InlineData("0,2756", 35, 36)]
    [InlineData("0,2834646", 36, 37)] // the file's "36/127" really needs 37 in float
    [InlineData("0,007874016", 0, 1)]
    public void ThresholdBoundary(string pressPoint, int rejected, int accepted)
    {
        Assert.Equal(accepted, Velocity.MinVelocity(YargBindsImporter.ParseFloat(pressPoint)));
        if (rejected > 0) Assert.Equal(0, Sim.Play(Single(pressPoint), $"38:{rejected}@0").Hits());
        Assert.Equal(1, Sim.Play(Single(pressPoint), $"38:{accepted}@0").Hits());
    }

    [Fact]
    public void RetriggerInsideDebounce_IsDropped()
    {
        var o = Sim.Play(Sim.FiveLane(), "38:75@0 38:0@3 38:80@10 38:0@13");
        Assert.Equal(1, o.Hits());
        Assert.Equal(HitResult.Debounced, o[2].Result);
    }

    [Fact]
    public void HitAfterDebounce_IsAccepted()
    {
        Assert.Equal(2, Sim.Play(Sim.FiveLane(), "38:75@0 38:0@3 38:80@25 38:0@28").Hits());
    }

    [Fact]
    public void RetriggerInsideDebounce_WithoutRelease_ThenLaterHit_IsAccepted()
    {
        // The release came during the window; its pending value must win at expiry, so the hit at 40 is a new press.
        Assert.Equal(2, Sim.Play(Sim.FiveLane(), "38:75@0 38:0@3 38:90@40").Hits());
    }

    [Fact]
    public void DifferentPads_DoNotBlockEachOther()
    {
        var o = Sim.Play(Sim.FiveLane(), "38:75@0 36:60@0 46:70@0.5 47:80@1 43:90@1 38:0@4 36:0@4 46:0@4 47:0@5 43:0@5");
        Assert.Equal(5, o.Hits());
    }

    [Fact]
    public void FastFill_AcrossToms_AllHit()
    {
        Assert.Equal(6, Sim.Play(Sim.FiveLane(), "38:80@0 38:0@2 47:80@30 47:0@32 43:80@60 43:0@62 38:80@90 38:0@92 47:80@120 47:0@122 43:80@150").Hits());
    }

    [Fact]
    public void Kick_KeepsItsOwnParameters()
    {
        // Kick: press point 1/127 and default 5 ms debounce (none in the file); action gate also 5 ms.
        var o = Sim.Play(Sim.FiveLane(), "36:1@0 36:0@2 36:5@6 36:0@8 36:5@9");
        Assert.Equal(2, o.Hits("Kick"));
        Assert.Equal(HitResult.Debounced, o[4].Result);
    }

    [Fact]
    public void TwoNotesOnOneLane_WithinActionDebounce_FireOnce()
    {
        // Yellow cymbal = 46 + 44 in the file. Both inside 5 ms -> one lane hit (YARG's impulse press timer).
        var o = Sim.Play(Sim.FiveLane(), "46:80@0 44:70@2 46:0@4 44:0@4 44:70@30");
        Assert.Equal(2, o.Hits("FiveLaneYellowCymbal"));
        Assert.Equal(HitResult.ActionGate, o[1].Result);
    }

    [Fact]
    public void NoteOnWithoutRelease_IsNotANewPress()
    {
        var o = Sim.Play(Single("0,2755905"), "38:80@0 38:80@50");
        Assert.Equal(1, o.Hits());
        Assert.Equal(HitResult.NoEdge, o[1].Result);
    }

    [Fact]
    public void UnmappedNote_ReturnsNothing()
    {
        Assert.Empty(Sim.Play(Sim.FiveLane(), "60:100@0"));
    }

    [Fact]
    public void Reset_ForgetsHeldState()
    {
        var p = Single("0,2755905", debounce: 0);
        Sim.Play(p, "38:80@0");
        p.Reset();
        Assert.Equal(1, Sim.Play(p, "38:80@100").Hits());
    }

    [Fact]
    public void ReleaseModes_AreRejectedForNow()
    {
        Assert.Throws<NotSupportedException>(() => new DrumProcessor([new ActionBinding("Pad", null, 5,
            [new ControlBinding(38, 64, null, 25, DebounceMode.Release)])]));
    }
}
