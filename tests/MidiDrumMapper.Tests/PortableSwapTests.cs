using System.IO.Compression;
using MidiDrumMapper.Core.Updates;
using Xunit;

namespace MidiDrumMapper.Tests;

/// <summary>The portable update: whatever goes wrong, the old program stays whole and Data\ is never touched.</summary>
public sealed class PortableSwapTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mdm-swap-").FullName;
    private string App => Path.Combine(_root, "app");
    private string New => Path.Combine(_root, "app", "Data", "updates", "0.3.0");
    private string Backup => Path.Combine(_root, "app", "Data", "updates", "backup");
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(250);

    public PortableSwapTests()
    {
        Write(App, "MidiDrumMapper.exe", "old exe");
        Write(App, "portable.txt", "old portable");
        Write(App, "LICENSE.txt", "old license");
        Write(App, "my notes.txt", "the user's own file");
        Write(Path.Combine(App, "Data"), "settings.json", """{"LastProfile":"x"}""");
        Write(Path.Combine(App, "Data", "profiles"), "Guitar Hero — 5 Lanes.json", "profile");
        Write(Path.Combine(App, "Data", "sessions"), "a.csv", "session");
        Write(New, "MidiDrumMapper.exe", "new exe");
        Write(New, "portable.txt", "new portable");
        Write(New, "LICENSE.txt", "new license");
        Write(New, "ADDED.txt", "added in this version");
    }

    public void Dispose() => Directory.Delete(_root, true);

    private static void Write(string folder, string name, string text)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name), text);
    }

    /// <summary>Every file of the copy but the update's own folder: path and content.</summary>
    private string[] Files(bool dataOnly = false) => Directory.GetFiles(dataOnly ? Path.Combine(App, "Data") : App, "*", SearchOption.AllDirectories)
        .Where(f => !f.Contains(Path.Combine("Data", "updates"))).Order().Select(f => $"{Path.GetRelativePath(App, f)}={Convert.ToHexString(File.ReadAllBytes(f))}").ToArray();

    [Fact]
    public void ReplacesTheProgramAndNothingElse()
    {
        var data = Files(dataOnly: true);
        PortableSwap.Apply(New, App, Backup, Short);
        Assert.Equal("new exe", File.ReadAllText(Path.Combine(App, "MidiDrumMapper.exe")));
        Assert.Equal("new license", File.ReadAllText(Path.Combine(App, "LICENSE.txt")));
        Assert.True(File.Exists(Path.Combine(App, "ADDED.txt")));
        Assert.Equal("the user's own file", File.ReadAllText(Path.Combine(App, "my notes.txt")));
        Assert.Equal(data, Files(dataOnly: true));
        Assert.Equal("old exe", File.ReadAllText(Path.Combine(Backup, "MidiDrumMapper.exe")));
        Assert.Empty(Directory.GetFiles(App, "*.new"));
    }

    [Fact]
    public void AnExeStillInUseUndoesEverything()
    {
        var before = Files();
        using (File.Open(Path.Combine(App, "MidiDrumMapper.exe"), FileMode.Open, FileAccess.Read, FileShare.Read)) // as a running exe: readable, not replaceable
            Assert.ThrowsAny<Exception>(() => PortableSwap.Apply(New, App, Backup, Short));
        Assert.Equal(before, Files());
    }

    [Theory]
    [InlineData("LICENSE.txt")]
    [InlineData("MidiDrumMapper.exe")]
    public void ANewFileThatCantBeWrittenUndoesEverything(string name)
    {
        Directory.CreateDirectory(Path.Combine(App, name + ".new", "in the way"));
        var before = Files();
        Assert.ThrowsAny<Exception>(() => PortableSwap.Apply(New, App, Backup, Short));
        Assert.Equal(before, Files());
    }

    [Fact]
    public void WithoutABackupNothingStarts()
    {
        Write(Path.GetDirectoryName(Backup)!, "backup", "a file where the folder should go");
        var before = Files();
        Assert.ThrowsAny<Exception>(() => PortableSwap.Apply(New, App, Backup, Short));
        Assert.Equal(before, Files());
    }

    [Fact]
    public void WaitsForAFileReleasedLate()
    {
        var held = File.Open(Path.Combine(App, "MidiDrumMapper.exe"), FileMode.Open, FileAccess.Read, FileShare.Read);
        var release = new Thread(() => { Thread.Sleep(300); held.Dispose(); });
        release.Start();
        PortableSwap.Apply(New, App, Backup, TimeSpan.FromSeconds(20));
        release.Join();
        Assert.Equal("new exe", File.ReadAllText(Path.Combine(App, "MidiDrumMapper.exe")));
    }

    [Fact]
    public void ANewVersionThatDoesntStartGivesTheOldOneBack()
    {
        var before = Files();
        PortableSwap.Apply(New, App, Backup, Short);
        PortableSwap.Restore(Backup, App, Directory.GetFiles(New).Select(f => Path.GetFileName(f)!), Short);
        Assert.Equal(before, Files());
    }

    // ---------- the ZIP ----------

    private string Zip(params string[] entries)
    {
        string path = Path.Combine(_root, Guid.NewGuid() + ".zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (string e in entries)
        {
            using var w = new StreamWriter(zip.CreateEntry(e).Open());
            w.Write("content of " + e);
        }
        return path;
    }

    private static readonly string[] Good = ["MIDI Drum Mapper/MidiDrumMapper.exe", "MIDI Drum Mapper/portable.txt", "MIDI Drum Mapper/LICENSE.txt"];

    [Fact]
    public void UnpacksThePortablePackage()
    {
        string to = Path.Combine(_root, "unpacked");
        Write(to, "left over.txt", "from an older attempt");
        PortableSwap.Unpack(Zip(Good), to);
        Assert.Equal(["LICENSE.txt", "MidiDrumMapper.exe", "portable.txt"], Directory.GetFiles(to).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("MIDI Drum Mapper/../evil.exe")]
    [InlineData("../evil.exe")]
    [InlineData("MIDI Drum Mapper/..\\evil.exe")]
    [InlineData("C:/evil.exe")]
    [InlineData("MIDI Drum Mapper/x:stream")]
    [InlineData("MIDI Drum Mapper/Data/settings.json")]
    [InlineData("MIDI Drum Mapper/Data")]
    [InlineData("MIDI Drum Mapper/LICENSE.TXT")]
    [InlineData("Other/readme.txt")]
    public void RefusesAnyOtherContent(string entry)
    {
        string to = Path.Combine(_root, "unpacked");
        Assert.Throws<InvalidDataException>(() => PortableSwap.Unpack(Zip([.. Good, entry]), to));
        Assert.False(Directory.Exists(to));
    }

    [Fact]
    public void RefusesAPackageWithoutTheProgram() =>
        Assert.Throws<InvalidDataException>(() => PortableSwap.Unpack(Zip("MIDI Drum Mapper/portable.txt"), Path.Combine(_root, "unpacked")));
}
