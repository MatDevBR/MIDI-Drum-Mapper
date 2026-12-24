using System.Diagnostics;
using NAudio.Midi;

namespace MidiDrumMapper;

/// <param name="Type">Status high nibble: 0x90 NoteOn, 0x80 NoteOff, 0xB0 CC...</param>
/// <param name="Channel">1-16.</param>
/// <param name="Ticks">Stopwatch timestamp taken when the callback ran (monotonic).</param>
readonly record struct MidiMsg(int Type, int Channel, int Data1, int Data2, long Ticks)
{
    public bool IsNote => Type is 0x90 or 0x80;
    /// <summary>NoteOff and NoteOn with velocity 0 are both releases (velocity 0), as in YARG's MIDI layer.</summary>
    public int Velocity => Type == 0x80 ? 0 : Data2;
}

/// <summary>
/// One winmm MIDI input chosen by name. Reconnects by name, since the device index changes when it is replugged.
/// Messages arrive on the winmm callback thread, one at a time.
/// </summary>
sealed class MidiSource(string? nameFilter, int? channel, Action<MidiMsg> onMessage) : IDisposable
{
    private MidiIn? _in;

    public string? DeviceName { get; private set; }
    public bool IsOpen => _in is not null;

    public static List<string> ListDevices() =>
        Enumerable.Range(0, MidiIn.NumberOfDevices).Select(i => MidiIn.DeviceInfo(i).ProductName).ToList();

    /// <summary>
    /// Call often; checks at most once a second. Opens the device if closed, closes it if it vanished.
    /// Returns true when the open state changed.
    /// </summary>
    public bool Poll(Action<string> log)
    {
        bool first = _lastPoll == 0;
        if (!first && Environment.TickCount64 - _lastPoll < 1000) return false;
        _lastPoll = Environment.TickCount64;
        bool changed = PollNow(log);
        if (first && _in is null) log(Tf($"Waiting for a MIDI input matching '{nameFilter}'. Connect the kit, or pick another input in MIDI."));
        return changed;
    }

    private long _lastPoll;

    private bool PollNow(Action<string> log)
    {
        var devices = ListDevices();
        // The exact name first ("DDRUM" must not open "2- DDRUM" listed before it), else the first that contains it.
        int index = devices.FindIndex(d => string.Equals(d, nameFilter, StringComparison.OrdinalIgnoreCase));
        if (index < 0) index = devices.FindIndex(d => nameFilter is null || d.Contains(nameFilter, StringComparison.OrdinalIgnoreCase));

        if (_in is not null)
        {
            if (devices.Contains(DeviceName!)) return false;
            Close();
            log(Tf($"MIDI device '{DeviceName}' disconnected."));
            return true;
        }

        if (index < 0) return false;
        try
        {
            var midiIn = new MidiIn(index);
            midiIn.MessageReceived += OnMessage;
            midiIn.ErrorReceived += (_, e) => log(Tf($"MIDI error message 0x{e.RawMessage:X8}"));
            midiIn.Start();
            _in = midiIn;
            DeviceName = devices[index];
            log(channel is null ? Tf($"MIDI device '{DeviceName}' open, all channels.") : Tf($"MIDI device '{DeviceName}' open, channel {channel}."));
            return true;
        }
        catch (Exception ex)
        {
            log(Tf($"Cannot open MIDI device '{devices[index]}': {ex.Message} (is another program using it?)"));
            return false;
        }
    }

    private void OnMessage(object? sender, MidiInMessageEventArgs e)
    {
        long ticks = Stopwatch.GetTimestamp();
        int raw = e.RawMessage;
        int status = raw & 0xFF;
        if (status >= 0xF0) return; // system messages (clock, active sensing)
        var msg = new MidiMsg(status & 0xF0, (status & 0x0F) + 1, (raw >> 8) & 0x7F, (raw >> 16) & 0x7F, ticks);
        if (channel is null || msg.Channel == channel) onMessage(msg);
    }

    private void Close()
    {
        var midiIn = _in;
        _in = null;
        if (midiIn is null) return;
        try { midiIn.Stop(); } catch { /* device already gone */ }
        midiIn.Dispose();
    }

    public void Dispose() => Close();
}
