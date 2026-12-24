using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using MidiDrumMapper.Core;

namespace MidiDrumMapper;

/// <summary>A MIDI message as the UI sees it, what each bound action made of it, and the key each hit sent (else null).</summary>
readonly record struct UiEvent(MidiMsg Msg, Outcome[] Outcomes, string?[] Keys)
{
    public int Note => Msg.Data1;
    public int Velocity => Msg.Velocity;
}

/// <summary>
/// One running mapper: game profile + drum kit, MIDI in, key out, recording. Shared by the console and the window.
/// MIDI callbacks run on the winmm thread; everything else (Apply, Toggle, Pump...) on the UI/console thread.
/// </summary>
sealed class Session : IDisposable
{
    private sealed record Mapping(DrumProcessor Processor, Dictionary<string, ushort> Keys);

    public Profile Profile { get; }
    public DrumKit Kit { get; }
    public bool DryRun { get; }
    public Stats Stats { get; } = new();
    public MidiSource Midi { get; private set; }
    /// <summary>Lines for the front end to show (console or window). Filled from any thread.</summary>
    public ConcurrentQueue<string> LogLines { get; } = new();
    /// <summary>Every note message, for the window. Filled only while <see cref="UiAttached"/>.</summary>
    public ConcurrentQueue<UiEvent> UiEvents { get; } = new();
    public bool UiAttached { get; set; }
    /// <summary>Per-event text log (console mode).</summary>
    public bool Verbose { get => _output.Verbose; set => _output.Verbose = value; }
    public bool OutputEnabled => _output.Enabled;
    public int HoldMs => _output.HoldMs;
    public string? RecordingPath { get; private set; }
    /// <summary>Stopwatch timestamp when the session started (time origin of the MIDI Monitor).</summary>
    public long StartTicks { get; } = Stopwatch.GetTimestamp();
    /// <summary>While the window waits for a pad (learn): hits are judged and shown, but never sent as keys.</summary>
    public bool Learning { get => _learning; set => _learning = value; }
    private volatile bool _learning;

    private readonly KeyOutput _output;
    private readonly Hotkey _hotkey;
    public bool HotkeyRegistered => _hotkey.Registered;
    private volatile Mapping _map = null!;
    private readonly ConcurrentQueue<string> _recordQueue = new();
    private volatile StreamWriter? _recorder;
    private long _t0;

    public Session(string profilePath, bool dryRun)
    {
        Profile = Profile.Load(profilePath);
        Kit = DrumKit.Load(Profile.DrumsPath);
        DryRun = dryRun;
        Apply();
        _output = new KeyOutput(Profile.HoldMs, dryRun, Stats, Log);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => _output.Dispose();
        AppDomain.CurrentDomain.UnhandledException += (_, _) => _output.Dispose();
        Midi = new MidiSource(Kit.Device, Kit.Channel, OnMidi);
        _hotkey = new Hotkey(Toggle, Log);
    }

    public IReadOnlyList<ActionBinding> Actions => Profile.ActionsOf(Kit);

    public void Log(string line) => LogLines.Enqueue(line);

    /// <summary>
    /// Rebuilds the processor and key map from <see cref="Kit"/> and <see cref="Profile"/> after an edit, and swaps
    /// them in for the MIDI thread. Debounce states restart. Throws on an invalid key name (nothing is swapped then).
    /// </summary>
    public void Apply()
    {
        var keys = Profile.Keys.Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
                               .ToDictionary(kv => kv.Key, kv => KeyNames.Parse(kv.Value));
        _map = new Mapping(new DrumProcessor(Profile.ProcessorActions(Kit)), keys);
    }

    public IReadOnlyList<string> Summary()
    {
        var lines = new List<string> { $"Profile '{Profile.Name}' | drums '{Kit.Name}' | group {Profile.Group} | hold {HoldMs} ms | channel {Kit.Channel?.ToString() ?? "all"}{(DryRun ? " | dry run" : "")}" };
        foreach (var a in Actions)
        {
            string notes = string.Join(", ", a.Controls.Select(c => $"{c.Note} (vel>={c.MinVelocity}, debounce {c.DebounceMs} ms)"));
            lines.Add($"  {a.Name,-22} -> {(Profile.Keys.TryGetValue(a.Name, out var k) && k != "" ? k : "(no key)"),-10} {notes}");
        }
        return lines;
    }

    private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    public static string TypeName(int type) => type switch { 0x90 => "NoteOn", 0x80 => "NoteOff", 0xB0 => "CC", 0xA0 => "PolyAT", 0xD0 => "ChanAT", 0xE0 => "Pitch", _ => $"0x{type:X2}" };

    private void OnMidi(MidiMsg m)
    {
        Interlocked.Increment(ref Stats.Received);
        var recorder = _recorder;
        if (!m.IsNote)
        {
            if (UiAttached) UiEvents.Enqueue(new UiEvent(m, [], []));
            if (recorder is not null) Record(m, "", "NonNote", "");
            return;
        }

        var map = _map; // read once: Apply may swap it from the UI thread
        bool send = !_learning; // read once too: a hit is sent whole or not at all
        var outcomes = map.Processor.Process(m.Data1, m.Velocity, Ms(m.Ticks));
        if (UiAttached)
            UiEvents.Enqueue(new UiEvent(m, outcomes.ToArray(), outcomes.Select(o => o.Result == HitResult.Hit && send && map.Keys.TryGetValue(o.Action, out var k) ? KeyNames.Name(k) : null).ToArray()));
        if (outcomes.Count == 0)
        {
            Interlocked.Increment(ref Stats.Unmapped);
            if (Verbose) Log($"note {m.Data1,3} vel {m.Velocity,3}  unmapped");
            if (recorder is not null) Record(m, "", "Unmapped", "");
            return;
        }
        foreach (var o in outcomes)
        {
            Stats.Count(o.Result);
            bool hasKey = map.Keys.TryGetValue(o.Action, out var key);
            if (o.Result == HitResult.Hit)
            {
                if (hasKey) { if (send) _output.Press(key, m.Ticks); }
                else Interlocked.Increment(ref Stats.Unmapped);
            }
            if (Verbose) Log($"note {m.Data1,3} vel {m.Velocity,3}  {o.Action,-22} {o.Result}{(o.Result == HitResult.Hit && hasKey ? $" -> {KeyNames.Name(key)}" : "")}");
        }
        if (recorder is not null)
            Record(m, string.Join('|', outcomes.Select(o => o.Action)), string.Join('|', outcomes.Select(o => o.Result)),
                string.Join('|', outcomes.Select(o => o.Result == HitResult.Hit && map.Keys.TryGetValue(o.Action, out var k) ? KeyNames.Name(k) : "")));
    }

    private void Record(MidiMsg m, string actions, string results, string keys) =>
        _recordQueue.Enqueue(SessionRecord.Line(Ms(m.Ticks - _t0), m.Channel, TypeName(m.Type), m.Data1,
            m.IsNote ? m.Velocity : m.Data2, actions, results, keys, _output.Enabled));

    public void Toggle()
    {
        _output.Enabled = !_output.Enabled;
        try { Console.Title = _output.Enabled ? "MIDI Drum Mapper - OUTPUT ON" : "MIDI Drum Mapper - output off"; }
        catch (IOException) { /* no console (started by double-click) */ }
        Log(!_output.Enabled ? Tr(">>> OUTPUT OFF: all keys released.")
            : DryRun ? Tr(">>> OUTPUT ON: drum hits are logged as keys (dry run).") : Tr(">>> OUTPUT ON: drum hits are sent as keys."));
    }

    public void SetHold(int ms)
    {
        _output.HoldMs = Profile.HoldMs = Math.Clamp(ms, 1, 1000);
        Log(Tf($"hold {_output.HoldMs} ms"));
        if (_recorder is not null)
            _recordQueue.Enqueue(string.Create(CultureInfo.InvariantCulture, $"# hold {_output.HoldMs} ms from {Ms(Stopwatch.GetTimestamp() - _t0):F3} ms"));
    }

    /// <summary>Switches the MIDI input (name filter, null = any) and channel (null = all). UI thread only.</summary>
    public void SetDevice(string? name, int? channel)
    {
        Midi.Dispose(); // stops the old winmm callbacks before the new input opens
        _output.ReleaseAll();
        Kit.Device = name;
        Kit.Channel = channel;
        Midi = new MidiSource(name, channel, OnMidi);
        Apply(); // fresh processor: a release may have been lost with the old input
        Log(Tf($"MIDI input: {name ?? Tr("any device")}, {(channel is null ? Tr("all channels") : Tf($"channel {channel}"))}."));
    }

    /// <summary>Starts a new CSV (never overwrites an existing file).</summary>
    public void StartRecording(string path)
    {
        StopRecording();
        var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
        foreach (var s in Summary()) writer.WriteLine($"# {s}");
        writer.WriteLine(SessionRecord.Header);
        writer.Flush();
        _recordQueue.Clear();
        _t0 = Stopwatch.GetTimestamp();
        RecordingPath = Path.GetFullPath(path);
        _recorder = writer;
        Log(Tf($"Recording to {RecordingPath}"));
    }

    public void StopRecording()
    {
        var writer = _recorder;
        if (writer is null) return;
        _recorder = null;
        FlushRecords(writer);
        foreach (var line in Stats.ToString().Split('\n')) writer.WriteLine($"# {line}");
        writer.Dispose();
        Log(Tf($"Recording saved: {RecordingPath}"));
        RecordingPath = null;
    }

    /// <summary>Call from the UI/console thread every few ms: device plug/unplug, recording flush.</summary>
    public void Pump()
    {
        if (Midi.Poll(Log) && !Midi.IsOpen)
        {
            _output.ReleaseAll();
            Apply(); // fresh processor: a release may have been lost with the device
        }
        if (_recorder is { } writer) FlushRecords(writer);
    }

    private void FlushRecords(StreamWriter writer)
    {
        if (_recordQueue.IsEmpty) return;
        while (_recordQueue.TryDequeue(out var row)) writer.WriteLine(row);
        writer.Flush();
    }

    public void Dispose()
    {
        _output.Dispose();
        _hotkey.Dispose();
        Midi.Dispose();
        StopRecording();
    }
}
