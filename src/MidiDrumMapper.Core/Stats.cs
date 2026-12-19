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

    public override string ToString()
    {
        long n = Interlocked.Read(ref _latencyCount);
        double us = 1_000_000.0 / Stopwatch.Frequency;
        string lat = n == 0 ? "n/a" : $"avg {Interlocked.Read(ref _latencyTicks) * us / n:F0} us, max {Interlocked.Read(ref _latencyMax) * us:F0} us";
        return $"MIDI events {Received} | hits {Hits} | releases {Releases} | rejected: velocity {BelowVelocity}, debounce {Debounced}, " +
               $"lane gate {ActionGate}, no-edge {NoEdge} | unmapped {Unmapped}\n" +
               $"keys down {KeysDown}, up {KeysUp} | conflicts {Conflicts} | send failures {SendFailures} | MIDI->SendInput {lat}";
    }
}
