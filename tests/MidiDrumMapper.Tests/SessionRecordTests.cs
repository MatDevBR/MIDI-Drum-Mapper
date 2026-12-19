using MidiDrumMapper.Core;

namespace MidiDrumMapper.Tests;

public class SessionRecordTests
{
    [Fact]
    public void Recording_ReplaysToTheSameResults()
    {
        // Write a session the way the app does: one row per MIDI message, results joined with '|'.
        var live = Sim.FiveLane();
        var rows = new List<string> { "# profile 'x', with commas, in a comment", SessionRecord.Header };
        var recorded = new List<string>();
        foreach (var (t, note, vel) in new[] { (0.0, 38, 75), (12.25, 38, 0), (20.0, 36, 1), (21.5, 46, 80), (23.0, 44, 70), (30.0, 38, 90), (31.0, 60, 100) })
        {
            var outcomes = live.Process(note, vel, t);
            string results = string.Join('|', outcomes.Select(o => o.Result));
            recorded.Add(results);
            rows.Add(SessionRecord.Line(t, 10, vel == 0 ? "NoteOff" : "NoteOn", note, vel, string.Join('|', outcomes.Select(o => o.Action)), results, "", true));
        }
        rows.Add(SessionRecord.Line(32, 10, "CC", 4, 127, "", "NonNote", "", true));
        rows.Add("# MIDI events 8 | hits 3");

        var replay = Sim.FiveLane();
        var replayed = SessionRecord.ReadNotes(string.Join("\r\n", rows))
            .Select(e => string.Join('|', replay.Process(e.Note, e.Velocity, e.TimeMs).Select(o => o.Result)))
            .ToList();

        Assert.Equal(recorded, replayed);
        Assert.Contains("12.250,10,NoteOff,38,0,FiveLaneRedDrum,Release,,1", rows); // '.' decimal whatever the culture
    }
}
