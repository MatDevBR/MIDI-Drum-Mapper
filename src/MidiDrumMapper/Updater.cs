using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using MidiDrumMapper.Core;
using MidiDrumMapper.Core.Updates;
using Microsoft.Win32;

namespace MidiDrumMapper;

/// <summary>Closing: the installer (or the new portable copy) is running and waits for this window to close.</summary>
enum UpdateStep { None, Checking, Available, Downloading, Ready, Installing, Closing }

/// <summary>
/// What the window shows; replaced as a whole, so a reader compares references. Error: why the last step failed.
/// Done: bytes downloaded. Package, Sha256: the checked file. CheckedAt: the last check that got an answer (local time).
/// </summary>
sealed record UpdateState(UpdateStep Step, Release? Release = null, UpdateError? Error = null, long Done = 0, string? Package = null, string? Sha256 = null, DateTime? CheckedAt = null);

/// <summary>
/// Looks for new versions, downloads and installs them. One per process: each profile switch opens another window on
/// another thread, and a download goes on through it. Knows nothing about MIDI or keys. The network and the disk are used
/// only on its own BelowNormal thread, one job at a time; public members are for the window's thread.
/// </summary>
sealed class Updater(SemVer installed, PackageKind? kind, bool allUsers, UpdateSource source, string publicKey, string folder)
{
    public const string DownloadPage = "https://github.com/MatDevBR/MIDI-Drum-Mapper/releases";
    /// <summary>The public half of the key that signs the updates (docs\RELEASING.md). Changing it cuts off every copy already installed.</summary>
    private const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEZt45+WC1PMIqEODI2CUsLMgMuI6rkplaAliNC15LymVNswa9s6LL6RskPA+gojkNbMkVIQk+edeVGoLO7SSbNg==";
#if UPDATE_TEST // build\update-test.ps1: a local server, another key and another installed copy; never in a release
    private const string AppId = "{0F7C5D1E-93B4-4C52-8E0B-7A61D2C4F9A8}";
#else
    private const string AppId = "{6B2E4F0A-8C1D-4E7B-9A3F-2D5C7E9B1A40}"; // installer\MidiDrumMapper.iss
#endif
    private static readonly TimeSpan Every = TimeSpan.FromHours(12), AfterFailure = TimeSpan.FromHours(1);

    public static Updater Current { get; } = Create();

    private volatile UpdateState _state = new(UpdateStep.None);
    private CancellationTokenSource? _stop;
    private FileStream? _held; // the package, unchangeable from its last check until this process ends
    private string? _note, _opened;
    private bool _started;
    private long _next = long.MaxValue; // Environment.TickCount64 of the next automatic check; never until Start

    public UpdateState State { get => _state; private set { _state = value; Trace($"{installed} {value.Step} {value.Error}"); } }
    public SemVer Installed => installed;
    /// <summary>Installed for every user: Windows asks for permission.</summary>
    public bool AllUsers => allUsers;
    public bool AutoCheck { get; private set; } = true;
    private bool Busy => State.Step is UpdateStep.Checking or UpdateStep.Downloading or UpdateStep.Installing or UpdateStep.Closing;

    private static Updater Create()
    {
        var version = SemVer.Parse(typeof(Updater).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion) ?? new(0, 0, 0);
        var (kind, allUsers) = Distribution();
#if UPDATE_TEST
        if (AppPaths.Portable is null && Environment.GetEnvironmentVariable("MIDI_DRUM_MAPPER_HOME") is null) throw new InvalidOperationException("test build: set MIDI_DRUM_MAPPER_HOME");
        string feed = Environment.GetEnvironmentVariable("MDM_TEST_FEED")!;
        return new(version, kind, allUsers, new(new(feed + "releases.json"), new(feed + "download/"), Test: true), Environment.GetEnvironmentVariable("MDM_TEST_KEY")!, Path.Combine(AppPaths.Local, "updates"));
#else
        return new(version, kind, allUsers, UpdateSource.GitHub, PublicKey, Path.Combine(AppPaths.Local, "updates"));
#endif
    }

    /// <summary>portable.txt: the ZIP. The uninstaller's key pointing at this folder: installed, for one user or for all. Neither (built from source): can't update itself.</summary>
    private static (PackageKind? Kind, bool AllUsers) Distribution()
    {
        if (AppPaths.Portable is not null) return (PackageKind.Portable, false);
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                using var key = root.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{AppId}_is1");
                if (key?.GetValue("InstallLocation") is string { Length: > 0 } at
                    && string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(at)), Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase))
                    return (PackageKind.Installer, hive == RegistryHive.LocalMachine);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { /* not this one */ }
        }
        return (null, false);
    }

    /// <summary>
    /// Turns the automatic checks on for this run (windows only, not the terminal); the first comes a few seconds after
    /// opening. opened: this is the first start of a new portable version, whose old one waits for this signal.
    /// </summary>
    public void Start(string? opened)
    {
        (_started, _opened) = (true, opened);
        if (SemVer.Parse(AppSettings.UpdatingTo()) is { } to)
            _note = installed.CompareTo(to) >= 0 ? Tf($"Updated to version {installed}.") : Tf($"The update wasn't installed. You still have version {installed}.");
        // The last update's package and backup. Not yet when the new version is still being watched: it may have to go back.
        if (opened is null && Directory.Exists(folder))
            try { Directory.Delete(folder, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* in use: the next start */ }
        AutoCheck = AppSettings.CheckUpdates();
        _next = Environment.TickCount64 + 5_000;
    }

    /// <summary>A window is on the screen: the update that led here, if any, is over.</summary>
    public void WindowOpened()
    {
        if (!_started) return;
        _started = false; // once
        AppSettings.SaveUpdatingTo(null);
        if (_opened is not null && EventWaitHandle.TryOpenExisting(_opened, out var signal)) using (signal) signal.Set();
        _opened = null;
    }

    /// <summary>How the last update went, once; null when there was none.</summary>
    public string? TakeNote()
    {
        if (_note is not null) Trace(_note);
        return Interlocked.Exchange(ref _note, null);
    }

    /// <summary>For build\update-test.ps1; not compiled into a release.</summary>
    [Conditional("UPDATE_TEST")]
    private static void Trace(string line)
    {
#if UPDATE_TEST
        File.AppendAllText(Environment.GetEnvironmentVariable("MDM_TEST_TRACE")!, line.TrimEnd() + "\n");
#endif
    }

    public void SetAutoCheck(bool on)
    {
        AutoCheck = on;
        AppSettings.SaveCheckUpdates(on);
    }

    /// <summary>Called now and then by the open window. quiet: no output on and no recording; a due check waits for it.</summary>
    public void Tick(bool quiet)
    {
        // shortcut: once a version is found it isn't checked again until the next start, enough unless the app stays open for weeks.
        if (quiet && AutoCheck && Environment.TickCount64 >= _next && !Busy && State.Release is null) Check();
    }

    public void Check()
    {
        if (Busy) return;
        var before = State;
        State = new(UpdateStep.Checking, CheckedAt: before.CheckedAt);
        Run(stop =>
        {
            using var client = Client();
            var release = client.Check(installed, kind, stop);
            Next(Every);
            return new(release is null ? UpdateStep.None : UpdateStep.Available, release, CheckedAt: DateTime.Now);
        }, ex =>
        {
            Next(ex?.RetryAfter is { } wait && wait > AfterFailure ? wait : AfterFailure);
            return before with { Step = UpdateStep.None, Release = null, Error = ex?.Error };
        });
    }

    public void Download()
    {
        if (Busy || State.Release is not { Package: not null } release) return;
        var available = State with { Step = UpdateStep.Available, Error = null, Done = 0, Package = null };
        State = available with { Step = UpdateStep.Downloading };
        Run(stop =>
        {
            Preflight(release);
            using var client = Client();
            long shown = 0;
            var (package, sha256) = client.Download(release, folder, done =>
            {
                if (done * 100 / release.Size == shown && done < release.Size) return; // the window moves in steps of 1%
                shown = done * 100 / release.Size;
                State = available with { Step = UpdateStep.Downloading, Done = done };
            }, stop);
            return available with { Step = UpdateStep.Ready, Package = package, Sha256 = sha256 };
        }, ex => available with { Error = ex?.Error });
    }

    /// <summary>
    /// Starts the installer or, in a portable copy, the new version in its helper mode. Closing comes only when that one
    /// has said it is running; until then a failure (permission denied, blocked by an antivirus) leaves this window as it was.
    /// </summary>
    public void Install()
    {
        if (State is not { Step: UpdateStep.Ready, Package: { } package, Sha256: { } sha256, Release: { } release }) return;
        var ready = State with { Error = null };
        State = ready with { Step = UpdateStep.Installing };
        AppSettings.SaveUpdatingTo(release.Version.ToString());
        Run(_ =>
        {
            if (OtherCopies()) throw new UpdateException(UpdateError.AnotherCopy);
            Hold(package, sha256);
            if (kind == PackageKind.Portable) StartSwap(package, release); else StartSetup(package);
            return ready with { Step = UpdateStep.Closing };
        }, ex =>
        {
            _held?.Dispose();
            _held = null;
            return ex?.Error == UpdateError.Damaged ? ready with { Step = UpdateStep.Available, Package = null, Error = ex.Error } : ready with { Error = ex?.Error };
        });
    }

    /// <summary>The file is still the one that was checked, and nobody can change it from here on.</summary>
    private void Hold(string package, string sha256)
    {
        try
        {
            _held = new FileStream(package, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (UpdateTrust.Sha256(_held) == sha256) return;
        }
        catch (IOException ex) { throw new UpdateException(UpdateError.Damaged, ex); }
        throw new UpdateException(UpdateError.Damaged);
    }

    /// <summary>The installer keeps the folder, the shortcuts and the mode of the first install; it only shows its progress (and errors).</summary>
    private void StartSetup(string package)
    {
        string signal = Signal();
        using var setup = Launch(package, "/SILENT", "/NORESTART", allUsers ? "/ALLUSERS" : "/CURRENTUSER",
            "/LANG=" + (AppSettings.Language() == Lang.Brazilian ? "ptbr" : "en"), "/UPDATE=" + signal);
        while (!setup.WaitForExit(100)) // Windows may be asking for permission: no time limit
            if (MutexExists(signal)) return;
        throw new UpdateException(UpdateError.NotInstalled);
    }

    private static bool MutexExists(string name)
    {
        try
        {
            if (!Mutex.TryOpenExisting(name, out var mutex)) return false;
            mutex.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException) { return true; } // made by an elevated installer
    }

    private void StartSwap(string package, Release release)
    {
        string to = Path.Combine(folder, release.Version.ToString()), name = Signal();
        try { PortableSwap.Unpack(package, to); }
        catch (InvalidDataException ex) { throw new UpdateException(UpdateError.Damaged, ex); }
        using var running = new EventWaitHandle(false, EventResetMode.ManualReset, name);
        using var helper = Launch(Path.Combine(to, PortableSwap.Exe), ApplyArgument, AppContext.BaseDirectory, Environment.ProcessId.ToString(), name, Lang.Current);
        for (var until = DateTime.UtcNow.AddMinutes(1); DateTime.UtcNow < until && !helper.HasExited;) // an antivirus may read it all first
            if (running.WaitOne(100)) return;
        if (!helper.HasExited) helper.Kill();
        throw new UpdateException(UpdateError.NotInstalled);
    }

    public const string ApplyArgument = "--apply-update", UpdatedArgument = "--updated";

    /// <summary>
    /// The new portable version, run from Data\updates to replace the old one: waits for it to close, swaps the files and
    /// opens the result. If the new version ends before showing a window, the old files come back. Writes no settings.
    /// </summary>
    public static int Apply(string app, int process, string signal, string language)
    {
        Lang.Set(language);
        string from = AppContext.BaseDirectory, updates = Path.Combine(app, "Data", "updates"), backup = Path.Combine(updates, "backup"), exe = Path.Combine(app, PortableSwap.Exe);
        if (!from.StartsWith(updates + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return 1;
        var patience = TimeSpan.FromSeconds(30);
        try
        {
            using var old = Process.GetProcessById(process);
            using (var running = EventWaitHandle.OpenExisting(signal)) running.Set();
            if (!old.WaitForExit(60_000)) return 3; // still open: nothing changes
        }
        catch (Exception ex) when (ex is ArgumentException or WaitHandleCannotBeOpenedException) { return 3; } // gone before it asked for this
        try
        {
            PortableSwap.Apply(from, app, backup, patience);
            if (Opens(exe)) return 0;
            PortableSwap.Restore(backup, app, Directory.GetFiles(from).Select(f => Path.GetFileName(f)!), patience);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* the old files are in place */ }
        catch (InvalidOperationException)
        {
            System.Windows.MessageBox.Show(Tf($"The update failed and the previous version couldn't be put back. Copy its files from this folder:\n\n{backup}"), "MIDI Drum Mapper", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            return 3;
        }
        Launch(exe).Dispose(); // says that the update wasn't installed (AppSettings.UpdatingTo)
        return 3;
    }

    /// <summary>Starts the new version and waits until it shows a window; false if it can't start or ends first.</summary>
    private static bool Opens(string exe)
    {
        string name = Signal();
        using var opened = new EventWaitHandle(false, EventResetMode.ManualReset, name);
        try
        {
            using var app = Launch(exe, UpdatedArgument, name);
            while (!opened.WaitOne(100)) if (app.HasExited) return opened.WaitOne(0);
            return true;
        }
        catch (UpdateException) { return false; }
    }

    private static string Signal() => "MIDI-Drum-Mapper-" + Guid.NewGuid().ToString("N");

    private static Process Launch(string exe, params string[] arguments)
    {
        // No console window: this app is a console program that drops its console when it has one of its own.
        var start = new ProcessStartInfo(exe, arguments) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe) };
        try { return Process.Start(start)!; }
        catch (Win32Exception ex) { throw new UpdateException(UpdateError.NotInstalled, ex); }
    }

    /// <summary>This same exe open once more: the installer would close it without asking, and a portable swap would fail.</summary>
    private static bool OtherCopies()
    {
        bool found = false;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Environment.ProcessPath)!))
            using (p)
                try { found |= p.Id != Environment.ProcessId && string.Equals(p.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase); }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { /* another user's, or just closed */ }
        return found;
    }

    /// <summary>Before downloading: room on the disk and, for a portable copy, a folder that can be written.</summary>
    private void Preflight(Release release)
    {
        if (kind == PackageKind.Portable)
        {
            string probe = Path.Combine(AppContext.BaseDirectory, "update.tmp");
            using (new FileStream(probe, FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
        }
        long free;
        try { free = new DriveInfo(folder).AvailableFreeSpace; }
        catch (ArgumentException) { return; } // a network folder: found out while writing
        if (free < RoomFor(release)) throw new UpdateException(UpdateError.NoRoom);
    }

    /// <summary>Free space an update takes: the package, its files unpacked, the new copy and the old one kept aside.</summary>
    public static long RoomFor(Release release) => release.Size * 5;

    public void Cancel() => _stop?.Cancel();

    private UpdateClient Client() => new(UpdateClient.Handler(), source, publicKey, installed);
    private void Next(TimeSpan wait) => Interlocked.Exchange(ref _next, Environment.TickCount64 + (long)Math.Min(wait.TotalMilliseconds, Every.TotalMilliseconds));

    /// <summary>job's result, or failed's, becomes the state. failed gets null when cancelled.</summary>
    private void Run(Func<CancellationToken, UpdateState> job, Func<UpdateException?, UpdateState> failed)
    {
        var stop = _stop = new CancellationTokenSource();
        new Thread(() =>
        {
            try { State = job(stop.Token); }
            catch (OperationCanceledException) { State = failed(null); }
            catch (UpdateException ex) { State = failed(ex); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { State = failed(UpdateException.Disk(ex)); }
            catch (Exception ex) { State = failed(new(UpdateError.Interrupted, ex)); } // whatever it is, it must not close the app in the middle of a song
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Updates" }.Start();
    }
}
