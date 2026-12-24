using NAudio.Midi;

namespace MidiDrumMapper;

/// <summary>
/// Setup step 1: every MIDI input open at once, only to see which one the kit is on (nothing is processed or sent).
/// Windows gives an input to one program at a time, so the owner must Dispose this before a Session opens the chosen
/// input, and other programs can't open them meanwhile.
/// </summary>
sealed class MidiProbe : IDisposable
{
    public sealed class Input
    {
        public required string Name { get; init; }
        public MidiIn? In;
        /// <summary>Open failed: another program holds it.</summary>
        public bool Busy;
        /// <summary>Channel of the last note-on (1-16), 0 before any. Written by the winmm thread.</summary>
        public volatile int Channel;
    }

    private readonly List<Input> _inputs = [];
    private long _lastPoll;

    public IReadOnlyList<Input> Inputs => _inputs;

    /// <summary>Call often; checks at most once a second. Opens new inputs (and retries busy ones), drops the ones
    /// gone. True when the list or a busy state changed.</summary>
    public bool Poll()
    {
        if (_lastPoll != 0 && Environment.TickCount64 - _lastPoll < 1000) return false;
        _lastPoll = Environment.TickCount64;
        var names = MidiSource.ListDevices();
        bool changed = false;
        foreach (var gone in _inputs.Where(i => !names.Contains(i.Name)).ToList())
        {
            Close(gone);
            _inputs.Remove(gone);
            changed = true;
        }
        for (int index = 0; index < names.Count; index++)
        {
            // shortcut: two inputs with the same name show as one, the first; fine until someone has two identical kits plugged in
            var input = _inputs.FirstOrDefault(i => i.Name == names[index]);
            if (input is null) { _inputs.Add(input = new Input { Name = names[index] }); changed = true; }
            if (input.In is not null) continue;
            try
            {
                var midiIn = new MidiIn(index);
                midiIn.MessageReceived += (_, e) =>
                {
                    int status = e.RawMessage & 0xFF;
                    if ((status & 0xF0) == 0x90 && ((e.RawMessage >> 16) & 0x7F) > 0) input.Channel = (status & 0x0F) + 1;
                };
                midiIn.Start();
                input.In = midiIn;
                changed |= input.Busy;
                input.Busy = false;
            }
            catch (Exception)
            {
                changed |= !input.Busy;
                input.Busy = true;
            }
        }
        return changed;
    }

    private static void Close(Input input)
    {
        var midiIn = input.In;
        input.In = null;
        if (midiIn is null) return;
        try { midiIn.Stop(); } catch { /* device already gone */ }
        midiIn.Dispose();
    }

    public void Dispose()
    {
        foreach (var i in _inputs) Close(i);
        _inputs.Clear();
    }
}
