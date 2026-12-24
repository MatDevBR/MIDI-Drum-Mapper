using System.Diagnostics;
using MidiDrumMapper;
using MidiDrumMapper.Core;

string? Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
int? Channel() => Arg("--channel") is { } c ? int.Parse(c) : null;

try
{
    if (args is [Updater.ApplyArgument, var app, var process, var signal, var language]) return Updater.Apply(app, int.Parse(process), signal, language);
    if (args.Contains("--list"))
    {
        var devices = MidiSource.ListDevices();
        Console.WriteLine(devices.Count == 0 ? "No MIDI inputs found." : string.Join(Environment.NewLine, devices.Select((d, i) => $"{i}: {d}")));
        return 0;
    }
    if (args.Contains("--monitor"))
        return Monitor(Arg("--device"), Channel());
    if (Arg("--import") is { } source)
        return Import(source, Arg("--out") ?? throw new InvalidDataException("--import needs --out drums/NAME.json"), Arg("--device"), Channel());
#if UPDATE_TEST_BROKEN
    return 9;
#endif
    if (args.Length == 0 || Arg(Updater.UpdatedArgument) is not null)
    {
        HideOwnConsole();
        return RunWindows(null, false, null, Arg(Updater.UpdatedArgument));
    }
    if (Arg("--profile") is { } profilePath)
    {
        if (!args.Contains("--console")) return RunWindows(profilePath, args.Contains("--dry-run"), Arg("--record"));
        using var session = new Session(profilePath, args.Contains("--dry-run"));
        if (Arg("--record") is { } record) session.StartRecording(record);
        if (session.DryRun) session.Toggle(); // nothing is sent in a dry run, so show the keys from the start
        RunConsole(session);
        session.Dispose();
        Print(session);
        Console.WriteLine(session.Stats);
        return 0;
    }

    Console.WriteLine("""
        MIDI Drum Mapper
          (no arguments)                              open the window with the last profile (setup the first time)
          --list                                     list MIDI inputs
          --monitor [--device NAME] [--channel N]     show incoming MIDI, send nothing
          --import FILE.yargbinds --out drums/X.json [--device NAME] [--channel N]
                                                      create a drum kit file from a YARG export (never overwrites)
          --profile FILE [--dry-run] [--record CSV] [--console]
                                                      open the mapping window (or the terminal with --console);
                                                      --dry-run: keys logged, never sent; --record: save a session CSV
        """);
    return 1;
}
catch (Exception ex) when (IsUserError(ex))
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    return 2;
}

// Bad files or arguments: shown to the user, not a crash.
static bool IsUserError(Exception ex) =>
    ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException or NotSupportedException or FormatException;

static void Print(Session s) { while (s.LogLines.TryDequeue(out var line)) Console.WriteLine(line); }

// Double-click: the console window belongs to this process only, so drop it. From a terminal it stays.
static void HideOwnConsole()
{
    if (Native.GetConsoleProcessList(new uint[2], 2) != 1) return;
    Native.FreeConsole();
    Console.SetOut(TextWriter.Null);
    Console.SetError(TextWriter.Null);
}

static void ShowError(string text) =>
    System.Windows.MessageBox.Show(text, "MIDI Drum Mapper", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);

// One window per profile; switching profile in the window closes it and opens the next one here. No profile to open
// (first start, last one gone) or "New drum kit…": the setup window, whose new profile opens with step 3 in Mapping.
static int RunWindows(string? path, bool dryRun, string? record, string? opened = null)
{
    Lang.Set(AppSettings.Language());
    Updater.Current.Start(opened);
    path ??= AppSettings.LastProfile();
    string? back = null; // "New drum kit…" cancelled: the profile it came from
    while (true)
    {
        string? note = null;
        if (path is null or MappingWindow.NewKit)
        {
            var setup = SetupWindow.Run(offerProfiles: path is null);
            if (setup is null)
            {
                if (back is null) return 0; // first start closed: nothing written, the setup shows again next time
                path = back;
            }
            else
            {
                path = setup.Profile;
                note = setup.Note;
                if (setup.Created) AppSettings.SaveSetup(new AppSettings.SetupState(path, []));
            }
            back = null;
        }
        Session session;
        try { session = new Session(path, dryRun); }
        catch (Exception ex) when (IsUserError(ex))
        {
            ShowError(Tf($"Cannot open {path}:\n\n{ex.Message}"));
            path = null;
            continue;
        }
        AppSettings.SaveLastProfile(path);
        if (note is not null) session.Log(note);
        using (session)
        {
            try
            {
                if (record is not null) session.StartRecording(record);
                record = null;
                if (dryRun) session.Toggle(); // nothing is sent in a dry run, so show the keys from the start
                string current = path;
                path = MappingWindow.Run(session);
                if (path == MappingWindow.NewKit) back = current;
            }
            catch (Exception ex)
            {
                session.Dispose(); // release keys before the message box waits
                ShowError(ex.Message);
                return 2;
            }
        }
        Print(session);
        Console.WriteLine(session.Stats);
        if (path is null) return 0;
    }
}

static int Import(string source, string outPath, string? device, int? channel)
{
    if (File.Exists(outPath)) throw new IOException($"{outPath} already exists; it was not overwritten.");
    var set = YargBindsImporter.Load(source);
    var kit = DrumKit.FromYargBinds(set, source, device, channel);
    kit.Save(outPath);
    Console.WriteLine($"Drum kit '{kit.Name}' written to {Path.GetFullPath(outPath)} (device {device ?? "any"}, channel {channel?.ToString() ?? "all"}).");
    foreach (var group in Enum.GetValues<DrumGroup>())
    {
        var actions = kit.Actions.ForGroup(group);
        Console.WriteLine($"  {group}: {actions.Count(a => a.Controls.Count > 0)} of {actions.Count} actions bound" +
                          (actions.Any(a => a.Controls.Count == 0) ? $" (empty: {string.Join(", ", actions.Where(a => a.Controls.Count == 0).Select(a => a.Name))})" : ""));
    }
    foreach (var w in set.Warnings) Console.WriteLine($"  warning: {w}");
    return 0;
}

static int Monitor(string? device, int? channel)
{
    var log = new System.Collections.Concurrent.ConcurrentQueue<string>();
    using var midi = new MidiSource(device, channel, m =>
        log.Enqueue($"{m.Ticks * 1000.0 / Stopwatch.Frequency,12:F1} ms  ch {m.Channel,2}  {Session.TypeName(m.Type),-7}  {m.Data1,3} ({Velocity.NoteName(m.Data1),-4})  {m.Data2,3}"));
    Console.WriteLine("Monitor: hit the pads. Q or Esc quits.");
    Loop(() =>
    {
        midi.Poll(log.Enqueue);
        while (log.TryDequeue(out var line)) Console.WriteLine(line);
    }, key => key is not (ConsoleKey.Q or ConsoleKey.Escape));
    return 0;
}

static void RunConsole(Session s)
{
    foreach (var line in s.Summary()) Console.WriteLine(line);
    Console.WriteLine($"""

        {(s.DryRun ? "DRY RUN: keys are logged, never sent." : "Output is OFF.")} Enter or {Hotkey.Description} (global) toggles output.
        V verbose log | S stats | + / - hold time | Q quit
        """);
    s.Verbose = s.DryRun;
    if (!s.DryRun) Console.Title = "MIDI Drum Mapper - output off";

    Loop(() => { s.Pump(); Print(s); }, key =>
    {
        switch (key)
        {
            case ConsoleKey.Enter: s.Toggle(); break;
            case ConsoleKey.V: s.Verbose = !s.Verbose; s.Log($"verbose log {(s.Verbose ? "on" : "off")}"); break;
            case ConsoleKey.S: s.Log(s.Stats.ToString()); break;
            case ConsoleKey.OemPlus or ConsoleKey.Add: s.SetHold(s.HoldMs + 1); break;
            case ConsoleKey.OemMinus or ConsoleKey.Subtract: s.SetHold(s.HoldMs - 1); break;
            case ConsoleKey.Q or ConsoleKey.Escape: return false;
        }
        return true;
    });
}

// Console thread: runs tick every 15 ms and reads keys until onKey returns false or Ctrl+C.
static void Loop(Action tick, Func<ConsoleKey, bool> onKey)
{
    bool quit = false;
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; quit = true; };
    while (!quit)
    {
        tick();
        while (!quit && !Console.IsInputRedirected && Console.KeyAvailable)
            quit = !onKey(Console.ReadKey(intercept: true).Key);
        Thread.Sleep(15);
    }
    tick();
}
