namespace MidiDrumMapper.Core;

/// <summary>
/// Pulse scheduling for output keys. Pure: the caller sends the key events and supplies the clock.
/// Conflict rule: a press on a key that is still down does not re-press it; it moves its release to now + hold.
/// A game that polls once a frame could not see an up+down inside one frame anyway.
/// </summary>
public sealed class KeyScheduler
{
    private readonly Dictionary<ushort, double> _releaseAt = [];

    public int HeldCount => _releaseAt.Count;

    /// <returns>true: send key down now. false: key already down, its hold was extended (a conflict).</returns>
    public bool Press(ushort key, double nowMs, double holdMs)
    {
        double until = nowMs + holdMs;
        if (_releaseAt.TryGetValue(key, out var current))
        {
            _releaseAt[key] = Math.Max(current, until);
            return false;
        }
        _releaseAt[key] = until;
        return true;
    }

    /// <summary>Moves keys whose hold has ended into <paramref name="due"/> (send key up for each).</summary>
    public void TakeDue(double nowMs, List<ushort> due)
    {
        foreach (var (key, at) in _releaseAt)
            if (at <= nowMs) due.Add(key);
        foreach (var key in due) _releaseAt.Remove(key);
    }

    /// <summary>Earliest pending release, or null when no key is down.</summary>
    public double? NextDeadline => _releaseAt.Count == 0 ? null : _releaseAt.Values.Min();

    /// <summary>Moves every held key into <paramref name="keys"/> (send key up for each).</summary>
    public void ReleaseAll(List<ushort> keys)
    {
        keys.AddRange(_releaseAt.Keys);
        _releaseAt.Clear();
    }
}
