using MidiDrumMapper.Core;

namespace MidiDrumMapper.Tests;

/// <summary>
/// Plays a MIDI sequence into a DrumProcessor without hardware. Syntax: "note:velocity@ms", space separated,
/// e.g. "38:75@0 38:0@12" is one snare hit at velocity 75 followed by its velocity-0 release.
/// </summary>
static class Sim
{
    public static List<Outcome> Play(DrumProcessor p, string sequence)
    {
        var all = new List<Outcome>();
        foreach (var ev in sequence.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var noteVel = ev.Split('@');
            var nv = noteVel[0].Split(':');
            all.AddRange(p.Process(int.Parse(nv[0]), int.Parse(nv[1]), double.Parse(noteVel[1], System.Globalization.CultureInfo.InvariantCulture)));
        }
        return all;
    }

    public static int Hits(this List<Outcome> o, string? action = null) =>
        o.Count(x => x.Result == HitResult.Hit && (action is null || x.Action == action));

    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MidiDrumMapper.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root not found");
    }

    public static string Fixtures => Path.Combine(RepoRoot(), "tests", "MidiDrumMapper.Tests", "Fixtures");

    public static string Fixture => Path.Combine(Fixtures, "sample-kit.yargbinds");

    public static DrumProcessor FiveLane() => new(YargBindsImporter.Load(Fixture).Actions.ForGroup(DrumGroup.FiveLane));
}
