using System.Runtime.InteropServices;

namespace MidiDrumMapper;

/// <summary>System-wide hotkey Ctrl+Shift+F12, so output can be stopped while the game has focus.</summary>
sealed class Hotkey : IDisposable
{
    // shortcut: fixed combination, make it a profile/setting when the GUI arrives.
    public const string Description = "Ctrl+Shift+F12";
    private const uint MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_NOREPEAT = 0x4000, VK_F12 = 0x7B, WM_HOTKEY = 0x312, WM_QUIT = 0x12;

    private readonly Thread _thread;
    private uint _threadId;
    public bool Registered { get; private set; }

    public Hotkey(Action onPressed, Action<string> log)
    {
        var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            _threadId = GetCurrentThreadId();
            bool ok = Registered = RegisterHotKey(IntPtr.Zero, 1, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, VK_F12);
            ready.Set();
            if (!ok) { log(Tf($"Global hotkey {Description} unavailable (used by another program). Use Enter in this window.")); return; }
            while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
                if (msg.message == WM_HOTKEY) onPressed();
            UnregisterHotKey(IntPtr.Zero, 1);
        }) { IsBackground = true, Name = "Hotkey" };
        _thread.Start();
        ready.Wait();
    }

    public void Dispose()
    {
        PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _thread.Join(500); // unregistered before the next profile's session registers it again
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }

    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
}
