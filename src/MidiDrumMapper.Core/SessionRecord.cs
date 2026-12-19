using System.Globalization;

namespace MidiDrumMapper.Core;

/// <summary>
/// CSV of a play session: one row per MIDI message, so a recording can be replayed through DrumProcessor.
/// Lines starting with '#' are comments (profile, final statistics). Decimal point is always '.'.
/// </summary>
public static class SessionRecord
{
    public const string Header = "time_ms,channel,type,note,velocity,actions,results,keys,output";

    /// <param name="actions">One entry per action bound to the note, joined with '|'; same for results and keys.</param>
    public static string Line(double timeMs, int channel, string type, int note, int velocity,
                              string actions, string results, string keys, bool output) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{timeMs:F3},{channel},{type},{note},{velocity},{actions},{results},{keys},{(output ? 1 : 0)}");

    /// <summary>The note events of a recording (NoteOn/NoteOff), in order, for replay.</summary>
    public static IEnumerable<(double TimeMs, int Note, int Velocity)> ReadNotes(string csv)
    {
        foreach (var line in csv.Split('\n'))
        {
            var f = line.TrimEnd('\r').Split(',');
            if (f.Length < 5 || line.StartsWith('#') || f[0] == "time_ms" || f[2] is not ("NoteOn" or "NoteOff")) continue;
            yield return (double.Parse(f[0], CultureInfo.InvariantCulture), int.Parse(f[3], CultureInfo.InvariantCulture),
                          int.Parse(f[4], CultureInfo.InvariantCulture));
        }
    }
}
