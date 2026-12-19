namespace MidiDrumMapper.Core;

public enum DebounceMode { Press, Release, PressAndRelease }

public enum DrumGroup { Elite, FourLane, FiveLane }

/// <summary>One MIDI note feeding an action, with YARG's per-control filters.</summary>
/// <param name="MinVelocity">1-127: lowest velocity that counts as a hit. Equivalent to YARG's PressPoint for integer
/// velocities: (float)v/127 &gt;= PressPoint ⇔ v &gt;= MinVelocity.</param>
/// <param name="YargPressPoint">The PressPoint as written in the imported .yargbinds, for display; null once edited.</param>
public sealed record ControlBinding(int Note, int MinVelocity, string? YargPressPoint, long DebounceMs, DebounceMode Mode);

/// <param name="Group">null = shared by every group (the kick).</param>
public sealed record ActionBinding(string Name, DrumGroup? Group, long DebounceMs, IReadOnlyList<ControlBinding> Controls);

public static class Bindings
{
    /// <summary>The group's actions plus the shared kick. Groups are never mixed.</summary>
    public static IReadOnlyList<ActionBinding> ForGroup(this IEnumerable<ActionBinding> actions, DrumGroup group) =>
        actions.Where(a => a.Group is null || a.Group == group).ToList();
}

public static class Velocity
{
    /// <summary>MIDI velocity normalized exactly like YARG's MIDI layer (Minis): float division by 127.</summary>
    public static float Normalize(int velocity) => velocity >= 127 ? 1f : velocity <= 0 ? 0f : velocity / 127f;

    /// <summary>Smallest velocity YARG would accept for this press point (compared in float, as YARG does); 128 = never.</summary>
    public static int MinVelocity(float pressPoint)
    {
        for (int v = 0; v <= 127; v++)
            if (Normalize(v) >= pressPoint) return v;
        return 128;
    }

    /// <summary>MIDI note name as YARG shows it: 38 = D2 (note 0 = C-1).</summary>
    public static string NoteName(int note) =>
        $"{new[] { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" }[note % 12]}{note / 12 - 1}";
}
