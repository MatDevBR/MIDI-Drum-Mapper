using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using MidiDrumMapper.Core;

namespace MidiDrumMapper;

/// <summary>
/// Owns every synthesized key. Presses come in from the MIDI thread through a queue; one high-priority thread sends
/// them and releases each key after the hold time. Every key it pressed is released on Stop/ReleaseAll/Dispose.
/// </summary>
sealed class KeyOutput : IDisposable
{
    private readonly ConcurrentQueue<(ushort Key, long Ticks)> _presses = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly KeyScheduler _scheduler = new();
    private readonly object _lock = new();
    private readonly List<ushort> _due = [];
    private readonly Stats _stats;
    private readonly bool _dryRun;
    private readonly Action<string> _log;
    private readonly Thread _thread;
    private volatile bool _enabled, _disposed;

    public int HoldMs { get; set; }
    public bool Verbose { get; set; }

    public KeyOutput(int holdMs, bool dryRun, Stats stats, Action<string> log)
    {
        HoldMs = holdMs;
        _dryRun = dryRun;
        _stats = stats;
        _log = log;
        Native.timeBeginPeriod(1); // 1 ms wait resolution so a 25 ms hold is not rounded up to the 15.6 ms tick
        _thread = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "KeyOutput" };
        _thread.Start();
    }

    public bool Enabled
    {
        get => _enabled;
        set { _enabled = value; if (!value) ReleaseAll(); }
    }

    /// <summary>Called from the MIDI thread. Never blocks.</summary>
    public void Press(ushort key, long midiTicks)
    {
        if (!_enabled) return;
        _presses.Enqueue((key, midiTicks));
        _wake.Set();
    }

    public void ReleaseAll()
    {
        lock (_lock)
        {
            _presses.Clear();
            _due.Clear();
            _scheduler.ReleaseAll(_due);
            foreach (var k in _due) Send(k, up: true);
            _due.Clear();
        }
    }

    private static double NowMs => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    private void Loop()
    {
        while (!_disposed)
        {
            double? next;
            lock (_lock) next = _scheduler.NextDeadline;
            int wait = next is null ? Timeout.Infinite : Math.Max(0, (int)Math.Ceiling(next.Value - NowMs));
            _wake.WaitOne(wait);

            lock (_lock)
            {
                double now = NowMs;
                while (_presses.TryDequeue(out var p))
                {
                    if (!_enabled) continue;
                    if (_scheduler.Press(p.Key, now, HoldMs))
                    {
                        Send(p.Key, up: false);
                        _stats.AddLatency(Stopwatch.GetTimestamp() - p.Ticks);
                    }
                    else
                    {
                        Interlocked.Increment(ref _stats.Conflicts);
                        if (Verbose) _log($"CONFLICT {KeyNames.Name(p.Key)} still down, hold extended");
                    }
                }
                _scheduler.TakeDue(now, _due);
                foreach (var k in _due) Send(k, up: true);
                _due.Clear();
            }
        }
    }

    private void Send(ushort key, bool up)
    {
        Interlocked.Increment(ref up ? ref _stats.KeysUp : ref _stats.KeysDown);
        if (_dryRun)
        {
            if (Verbose) _log($"{(up ? "UP  " : "DOWN")} {KeyNames.Name(key)}");
            return;
        }

        uint flags = Native.KEYEVENTF_SCANCODE | (up ? Native.KEYEVENTF_KEYUP : 0) | ((key & 0xFF00) == 0xE000 ? Native.KEYEVENTF_EXTENDEDKEY : 0);
        var input = new Native.INPUT { type = Native.INPUT_KEYBOARD, u = new() { ki = new() { wScan = (ushort)(key & 0xFF), dwFlags = flags } } };
        if (Native.SendInput(1, [input], Marshal.SizeOf<Native.INPUT>()) != 1)
        {
            Interlocked.Increment(ref _stats.SendFailures);
            // Usual cause: UIPI. A game running as administrator ignores input from a non-elevated process.
            _log(Tf($"SendInput failed for {KeyNames.Name(key)} {(up ? Tr("up") : Tr("down"))}: {new Win32Exception(Marshal.GetLastWin32Error()).Message}"));
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _enabled = false;
        ReleaseAll();
        _disposed = true;
        _wake.Set();
        _thread.Join(500);
        Native.timeEndPeriod(1);
    }
}

/// <summary>Key names in profiles are ConsoleKey names (D, F, Spacebar, Backspace...) plus the alias Space.</summary>
static class KeyNames
{
    private static readonly Dictionary<ushort, string> Names = [];

    /// <returns>Scan code; 0xE0xx for extended keys.</returns>
    public static ushort Parse(string name)
    {
        string n = name.Trim().Equals("Space", StringComparison.OrdinalIgnoreCase) ? "Spacebar" : name.Trim();
        if (!Enum.TryParse<ConsoleKey>(n, ignoreCase: true, out var ck) || int.TryParse(n, out _))
            throw new InvalidDataException(Tf($"Unknown key name '{name}'. Use ConsoleKey names: A-Z, D0-D9, Spacebar, Backspace, F1..."));
        ushort scan = (ushort)Native.MapVirtualKey((uint)ck, Native.MAPVK_VK_TO_VSC_EX);
        if (scan == 0) throw new InvalidDataException(Tf($"Key '{name}' has no scan code on this keyboard layout."));
        Names[scan] = name;
        return scan;
    }

    public static string Name(ushort scan) => Names.TryGetValue(scan, out var n) ? n : $"scan 0x{scan:X}";
}

static class Native
{
    public const uint INPUT_KEYBOARD = 1, KEYEVENTF_EXTENDEDKEY = 0x1, KEYEVENTF_KEYUP = 0x2, KEYEVENTF_SCANCODE = 0x8;
    public const uint MAPVK_VK_TO_VSC_EX = 4;

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT { public uint type; public InputUnion u; }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    public static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("winmm.dll")]
    public static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    public static extern uint timeEndPeriod(uint uPeriod);

    [DllImport("kernel32.dll")]
    public static extern uint GetConsoleProcessList(uint[] processList, uint count);

    [DllImport("kernel32.dll")]
    public static extern bool FreeConsole();
}
