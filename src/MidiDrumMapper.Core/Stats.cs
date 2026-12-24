using System.Diagnostics;

namespace MidiDrumMapper.Core;

/// <summary>Counters written from the MIDI and output threads, read from the console thread.</summary>
public sealed class Stats
{
    public long Received, Hits, Releases, BelowVelocity, Debounced, ActionGate, NoEdge, Unmapped;
    public long KeysDown, KeysUp, Conflicts, SendFailures;
    private long _latencyTicks, _latencyMax, _latencyCount;

    public void Count(HitResult r)
    {
        switch (r)
        {
            case HitResult.Hit: Interlocked.Increment(ref Hits); break;
            case HitResult.Release: Interlocked.Increment(ref Releases); break;
            case HitResult.BelowVelocity: Interlocked.Increment(ref BelowVelocity); break;
            case HitResult.Debounced: Interlocked.Increment(ref Debounced); break;
            case HitResult.ActionGate: Interlocked.Increment(ref ActionGate); break;
            case HitResult.NoEdge: Interlocked.Increment(ref NoEdge); break;
        }
    }

    /// <summary>Time from MIDI callback entry to SendInput returning, in Stopwatch ticks.</summary>
    public void AddLatency(long ticks)
    {
        Interlocked.Add(ref _latencyTicks, ticks);
        Interlocked.Increment(ref _latencyCount);
        long max;
        while (ticks > (max = Interlocked.Read(ref _latencyMax)) && Interlocked.CompareExchange(ref _latencyMax, ticks, max) != max) { }
    }

    /// <summary>MIDI callback to SendInput return, e.g. "avg 759 us, max 6386 us"; "n/a" before the first key.</summary>
    public string LatencyText() => LatencyText(s => s.ToString());

    /// <summary>Tf: Lang.Tf for the window.</summary>
    public string LatencyText(Func<FormattableString, string> Tf)
    {
        long n = Interlocked.Read(ref _latencyCount);
        double us = 1_000_000.0 / Stopwatch.Frequency;
        return n == 0 ? "n/a" : Tf($"avg {Interlocked.Read(ref _latencyTicks) * us / n:F0} us, max {Interlocked.Read(ref _latencyMax) * us:F0} us");
    }

    /// <summary>Zeroes every counter. A count racing with it may land before or after the reset.</summary>
    public void Reset()
    {
        Interlocked.Exchange(ref Received, 0); Interlocked.Exchange(ref Hits, 0); Interlocked.Exchange(ref Releases, 0);
        Interlocked.Exchange(ref BelowVelocity, 0); Interlocked.Exchange(ref Debounced, 0); Interlocked.Exchange(ref ActionGate, 0);
        Interlocked.Exchange(ref NoEdge, 0); Interlocked.Exchange(ref Unmapped, 0); Interlocked.Exchange(ref KeysDown, 0);
        Interlocked.Exchange(ref KeysUp, 0); Interlocked.Exchange(ref Conflicts, 0); Interlocked.Exchange(ref SendFailures, 0);
        Interlocked.Exchange(ref _latencyTicks, 0); Interlocked.Exchange(ref _latencyMax, 0); Interlocked.Exchange(ref _latencyCount, 0);
    }

    /// <summary>In English: the terminal and the session CSV.</summary>
    public override string ToString() => Text(s => s.ToString());

    public string Text(Func<FormattableString, string> Tf)
    {
        string lat = LatencyText(Tf);
        return Tf($"MIDI events {Received} | hits {Hits} | releases {Releases} | rejected: velocity {BelowVelocity}, debounce {Debounced}, lane gate {ActionGate}, no-edge {NoEdge} | unmapped {Unmapped}\nkeys down {KeysDown}, up {KeysUp} | conflicts {Conflicts} | send failures {SendFailures} | MIDI->SendInput {lat}");
    }
}
