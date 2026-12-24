using System.IO.Compression;

namespace MidiDrumMapper.Core.Updates;

/// <summary>
/// Replaces the files of a portable copy. Runs in the new version's own process, after the old one has closed: a running
/// single-file app reads its exe again whenever it needs another part of it, so its file must not change under it.
/// Only the program's files are touched, never Data\ (the user's kits, profiles, sessions and settings).
/// </summary>
public static class PortableSwap
{
    public const string Exe = "MidiDrumMapper.exe", Marker = "portable.txt", Folder = "MIDI Drum Mapper";
    private const long UnpackedLimit = 1L << 30;

    /// <summary>Unpacks a checked portable ZIP: flat files under "MIDI Drum Mapper/" only. Anything else refuses the whole ZIP.</summary>
    public static void Unpack(string zip, string to)
    {
        using var archive = ZipFile.OpenRead(zip);
        var files = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            if (entry.FullName == Folder + "/") continue;
            string name = entry.FullName.StartsWith(Folder + "/", StringComparison.Ordinal) ? entry.FullName[(Folder.Length + 1)..] : "";
            if (name == "" || name != Path.GetFileName(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.TrimEnd('.', ' ') != name
                || name.Equals("Data", StringComparison.OrdinalIgnoreCase) || !files.TryAdd(name, entry))
                throw new InvalidDataException($"unexpected file in the package: {entry.FullName}");
        }
        if (!files.ContainsKey(Exe) || !files.ContainsKey(Marker) || files.Values.Sum(f => f.Length) > UnpackedLimit)
            throw new InvalidDataException("not a portable package");
        if (Directory.Exists(to)) Directory.Delete(to, true);
        Directory.CreateDirectory(to);
        foreach (var (name, entry) in files) entry.ExtractToFile(Path.Combine(to, name));
    }

    /// <summary>
    /// Copies the files of from over the ones in app, after a copy of the old ones in backup. Each file is written beside
    /// the old one and then takes its name in one step, the exe last. On failure the old files are back and it throws
    /// (InvalidOperationException: they couldn't be put back; they are in backup).
    /// </summary>
    public static void Apply(string from, string app, string backup, TimeSpan patience)
    {
        var names = Directory.GetFiles(from).Select(f => Path.GetFileName(f)!).OrderBy(n => n.Equals(Exe, StringComparison.OrdinalIgnoreCase)).ToList();
        if (Directory.Exists(backup)) Directory.Delete(backup, true);
        Directory.CreateDirectory(backup);
        foreach (string name in names.Where(n => File.Exists(Path.Combine(app, n)))) File.Copy(Path.Combine(app, name), Path.Combine(backup, name));
        var done = new List<string>();
        try
        {
            foreach (string name in names) Prepare(Path.Combine(from, name), Path.Combine(app, name));
            foreach (string name in names) { Take(Path.Combine(app, name), patience); done.Add(name); }
        }
        catch
        {
            foreach (string name in names) TryDelete(Path.Combine(app, name) + ".new");
            Restore(backup, app, done, patience);
            throw;
        }
    }

    /// <summary>Puts the files of backup back. replaced: the names the update wrote; one that wasn't there before goes away. Throws InvalidOperationException if it can't.</summary>
    public static void Restore(string backup, string app, IEnumerable<string> replaced, TimeSpan patience)
    {
        foreach (string name in replaced)
        {
            string old = Path.Combine(backup, name), path = Path.Combine(app, name);
            if (!File.Exists(old)) { TryDelete(path); continue; }
            try { Prepare(old, path); Take(path, patience); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new InvalidOperationException($"{path} could not be put back", ex); }
        }
    }

    private static void Prepare(string source, string path)
    {
        using var from = File.OpenRead(source);
        using var to = new FileStream(path + ".new", FileMode.Create, FileAccess.Write, FileShare.None);
        from.CopyTo(to);
        to.Flush(flushToDisk: true);
    }

    /// <summary>path.new becomes path in one rename. Retries for a while: an antivirus may still be reading the file.</summary>
    private static void Take(string path, TimeSpan patience)
    {
        for (var until = DateTime.UtcNow + patience; ; Thread.Sleep(100))
        {
            try { File.Move(path + ".new", path, overwrite: true); return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && DateTime.UtcNow < until) { }
        }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
