namespace MidiDrumMapper.Core;

public enum HitResult
{
    /// <summary>Accepted hit: emit the action's key.</summary>
    Hit,
    /// <summary>Velocity 0 (NoteOn v0 or NoteOff): a release, never a hit.</summary>
    Release,
    /// <summary>Velocity above 0 but below the control's press point.</summary>
    BelowVelocity,
    /// <summary>Inside the control's debounce window after its last press.</summary>
    Debounced,
    /// <summary>Control pressed, but the action fired less than its own debounce ago (e.g. two notes on one lane).</summary>
    ActionGate,
    /// <summary>Control already pressed (no release in between): YARG counts no new press.</summary>
    NoEdge,
}

public readonly record struct Outcome(string Action, int Note, int Velocity, HitResult Result);

/// <summary>
/// Turns MIDI note events into drum hits with YARG's semantics (RuntimeSingleButtonBinding in Press mode +
/// RuntimeImpulseBinding's per-action press timer). Not thread-safe: feed it from one thread (the MIDI callback).
/// Times are monotonic milliseconds.
/// </summary>
public sealed class DrumProcessor
{
    private sealed class ActionState(ActionBinding cfg)
    {
        public readonly ActionBinding Cfg = cfg;
        public double LastHit = double.NegativeInfinity;
    }

    private sealed class ControlState(ControlBinding cfg, ActionState action)
    {
        public readonly ControlBinding Cfg = cfg;
        public readonly ActionState Action = action;
        public int State;   // last velocity applied (0 = released)
        public int Pending; // last velocity received while the debounce timer runs
        public double TimerStart = double.NaN; // NaN = debounce timer not running

        public bool IsPressed => State >= Cfg.MinVelocity;
    }

    private readonly List<ControlState>[] _byNote = new List<ControlState>[128];
    private readonly List<ControlState> _all = [];
    private readonly List<Outcome> _outcomes = [];

    public DrumProcessor(IEnumerable<ActionBinding> actions)
    {
        foreach (var a in actions)
        {
            var action = new ActionState(a);
            foreach (var c in a.Controls)
            {
                if (c.Mode != DebounceMode.Press)
                    throw new NotSupportedException(Tf($"{a.Name} note {c.Note}: DebounceMode {c.Mode} is not supported yet (only Press)."));
                var cs = new ControlState(c, action);
                (_byNote[c.Note] ??= []).Add(cs);
                _all.Add(cs);
            }
        }
    }

    public bool IsMapped(int note) => note is >= 0 and < 128 && _byNote[note] is not null;

    /// <summary>
    /// Processes one note event. Returns one outcome per control bound to the note (empty if unmapped).
    /// The returned list is reused by the next call.
    /// </summary>
    public IReadOnlyList<Outcome> Process(int note, int velocity, double timeMs)
    {
        _outcomes.Clear();
        if (!IsMapped(note)) return _outcomes;
        foreach (var c in _byNote[note])
            _outcomes.Add(new Outcome(c.Action.Cfg.Name, note, velocity, Update(c, velocity, timeMs)));
        return _outcomes;
    }

    /// <summary>Forget all pressed states (after a reconnect, a release may have been lost).</summary>
    public void Reset()
    {
        foreach (var c in _all) { c.State = 0; c.Pending = 0; c.TimerStart = double.NaN; }
    }

    private static HitResult Update(ControlState c, int velocity, double t)
    {
        long db = c.Cfg.DebounceMs;

        // Lazy timer expiry: YARG resolves it each frame; we resolve it at the next event for this control, using the
        // value pending at expiry. In Press mode the timer only runs while pressed, so expiry can never be a press.
        if (!double.IsNaN(c.TimerStart) && t >= c.TimerStart + db)
        {
            c.State = c.Pending;
            c.TimerStart = double.NaN;
        }

        c.Pending = velocity;
        bool belowVelocity = velocity > 0 && velocity < c.Cfg.MinVelocity;
        if (!double.IsNaN(c.TimerStart))
            return velocity == 0 ? HitResult.Release : belowVelocity ? HitResult.BelowVelocity : HitResult.Debounced;

        bool wasPressed = c.IsPressed;
        c.State = velocity;
        bool justPressed = !wasPressed && c.IsPressed;
        if (justPressed && db > 0) c.TimerStart = t;

        if (velocity == 0) return HitResult.Release;
        if (belowVelocity) return HitResult.BelowVelocity;
        if (!justPressed) return HitResult.NoEdge;

        var action = c.Action;
        if (t < action.LastHit + action.Cfg.DebounceMs) return HitResult.ActionGate;
        action.LastHit = t;
        return HitResult.Hit;
    }
}
