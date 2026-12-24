using MidiDrumMapper.Core;

namespace MidiDrumMapper.Tests;

public class PadTests
{
    private static string Temp() => Path.Combine(Path.GetTempPath(), $"kit-{Guid.NewGuid():N}.json");
    private static int Index(PadPiece p) => (int)p;
    private static int PadOf(DrumKit kit, int note) => kit.Zones().ToList().FindIndex(p => p.Notes.Contains(note));

    [Fact]
    public void KitWithoutPads_HasOnlySuggestions_AndSavesNoPads()
    {
        string path = Temp();
        try
        {
            var kit = DrumKit.Load(Path.Combine(Sim.RepoRoot(), "drums", "ddrum.json"));
            Assert.Null(kit.Pads);
            Assert.All(kit.PadList, p => Assert.Empty(p.Notes)); // nothing confirmed
            Assert.Equal(DrumKit.GeneralMidiPads.Select(p => string.Join(',', p.Notes)), kit.Zones().Select(p => string.Join(',', p.Notes)));
            Assert.Equal(Index(PadPiece.Snare), PadOf(kit, 40));
            Assert.True(kit.IsSuggested(Index(PadPiece.Snare), 40));
            Assert.Equal(Index(PadPiece.HhPedal), PadOf(kit, 44));
            Assert.Equal(-1, PadOf(kit, 27));
            kit.Save(path);
            Assert.DoesNotContain("\"pads\"", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void GeneralMidiPads_OnePerFixedPiece_InPieceOrder_NoSharedNote()
    {
        Assert.Equal(Enum.GetValues<PadPiece>().Where(p => p != PadPiece.Extra), DrumKit.GeneralMidiPads.Select(p => p.Piece));
        var notes = DrumKit.GeneralMidiPads.SelectMany(p => p.Notes).ToList();
        Assert.Equal(notes.Count, notes.Distinct().Count());
    }

    [Fact]
    public void ConfirmedZones_EndTheSuggestions_OfTheirPadOnly()
    {
        var kit = DrumKit.CreateEmpty("Test");
        int snare = Index(PadPiece.Snare), tom1 = Index(PadPiece.Tom1);
        Assert.Equal(-1, kit.AddZone(snare, 38));
        Assert.Equal([38], kit.Zones()[snare].Notes);         // 037 and 040 no longer suggested
        Assert.Equal(-1, PadOf(kit, 40));
        Assert.False(kit.IsSuggested(snare, 38));
        Assert.Equal([48, 50], kit.Zones()[tom1].Notes);       // untouched pads keep theirs

        Assert.Equal(snare, kit.AddZone(tom1, 38));            // moved: reports where it came from
        Assert.Equal([38], kit.PadList[tom1].Notes);
        Assert.Equal([37, 40], kit.Zones()[snare].Notes);      // snare has no zone again: suggestions back, minus 038 (Tom 1's now)
        Assert.Equal(1, kit.Zones().Count(p => p.Notes.Contains(38)));

        kit.RemoveZone(38);
        Assert.Equal([48, 50], kit.Zones()[tom1].Notes);       // no zone left: suggestions back
        Assert.Equal(DrumKit.GeneralMidiPads[0].Notes, [42, 46]); // the defaults are never edited
    }

    [Fact]
    public void ExtraPads_CreateDeleteAndRoundTrip()
    {
        string path = Temp();
        try
        {
            var kit = DrumKit.CreateEmpty("Test");
            kit.AddZone(Index(PadPiece.Tom1), 50);
            int tom3 = kit.CreatePad(" Tom 3 ", PadKind.Drum, 50);  // takes 050 off Tom 1
            int cowbell = kit.CreatePad("Cowbell", PadKind.Percussion, 56);
            kit.RenamePad(Index(PadPiece.Tom2), "  Mid tom ");
            Assert.Equal([10, 11], new[] { tom3, cowbell });
            Assert.Equal("Tom 3", kit.PadList[tom3].Name);
            Assert.Empty(kit.PadList[Index(PadPiece.Tom1)].Notes);
            Assert.Equal(tom3, PadOf(kit, 50));
            Assert.Throws<InvalidOperationException>(() => kit.DeletePad(Index(PadPiece.Kick)));

            kit.Save(path);
            var back = DrumKit.Load(path);
            Assert.Equal(kit.PadList.Select(p => (p.Piece, p.Name, p.Kind, string.Join(',', p.Notes))),
                back.PadList.Select(p => (p.Piece, p.Name, p.Kind, string.Join(',', p.Notes))));

            back.DeletePad(tom3);
            Assert.Equal(Index(PadPiece.Tom1), PadOf(back, 50));   // Tom 1 has no zone: 050 is its suggestion again
            Assert.True(back.IsSuggested(Index(PadPiece.Tom1), 50));
            Assert.Equal("Cowbell", back.PadList[^1].Name);

            for (int n = 0; n < DrumKit.MaxExtraPads - 1; n++) back.CreatePad($"X{n}", PadKind.Cymbal, 100 + n);
            Assert.Throws<InvalidOperationException>(() => back.CreatePad("One too many", PadKind.Drum, 120));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void PadsFromFile_AreCheckedAndCompleted()
    {
        string path = Temp();
        try
        {
            File.WriteAllText(path, """{ "name": "K", "actions": [], "pads": [ { "piece": "Extra", "name": "Cowbell", "notes": [56], "kind": "Percussion" }, { "piece": "Kick", "name": "", "notes": [36] }, { "piece": "Snare", "name": "Snare", "notes": [38] } ] }""");
            var kit = DrumKit.Load(path);
            Assert.Equal([.. Enum.GetValues<PadPiece>().Where(p => p != PadPiece.Extra), PadPiece.Extra], kit.PadList.Select(p => p.Piece));
            Assert.Equal("Kick", kit.PadList[Index(PadPiece.Kick)].Name);
            Assert.Empty(kit.PadList[Index(PadPiece.Crash)].Notes);
            Assert.True(kit.IsSuggested(Index(PadPiece.Crash), 49)); // a piece with no zone still gets its suggestion
            Assert.Equal(-1, PadOf(kit, 35));                         // the kick has a zone: no suggestion
            Assert.True(kit.PadList[^1] is { Name: "Cowbell", Kind: PadKind.Percussion, Cymbal: false });

            foreach (var bad in new[]
            {
                """{ "name": "K", "actions": [], "pads": [ { "piece": "Kick", "name": "A", "notes": [36] }, { "piece": "Snare", "name": "B", "notes": [36] } ] }""",
                """{ "name": "K", "actions": [], "pads": [ { "piece": "Kick", "name": "A", "notes": [] }, { "piece": "Kick", "name": "B", "notes": [] } ] }""",
                """{ "name": "K", "actions": [], "pads": [ { "piece": "Kick", "name": "A", "notes": [128] } ] }""",
                "{ \"name\": \"K\", \"actions\": [], \"pads\": [ " + string.Join(", ", Enumerable.Range(0, 9).Select(n => $"{{ \"piece\": \"Extra\", \"name\": \"E\", \"notes\": [{n}] }}")) + " ] }",
            })
            {
                File.WriteAllText(path, bad);
                Assert.Throws<InvalidDataException>(() => DrumKit.Load(path));
            }
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void LinkAddsAndMoveReplaces_OneHitOneLaneUnlessAskedOtherwise()
    {
        var kit = DrumKit.CreateEmpty("Test");
        string red = "FiveLaneRedDrum", blue = "FiveLaneBlueDrum";
        var five = Layouts.FiveLane.Lanes.SelectMany(l => l.Actions).ToList();
        kit.Link([38], red);
        kit.Link([38, 40], red); // adds only what is missing
        var redNotes = kit.Actions.First(a => a.Name == red).Controls;
        Assert.Equal([38, 40], redNotes.Select(c => c.Note));
        Assert.All(redNotes, c => Assert.Equal((20, 25L), (c.MinVelocity, c.DebounceMs)));

        string Hits(string seq) => string.Join(' ', Sim.Play(new DrumProcessor(kit.Actions), seq).Where(o => o.Result == HitResult.Hit).Select(o => o.Action));

        kit.Link([40], blue); // also link: 040 feeds both lanes
        Assert.Equal($"{red} {blue}", Hits("40:100@0"));

        kit.Unlink([40], five.Where(a => a != blue).ToList()); // move to Blue
        kit.Link([40], blue);
        Assert.Equal(blue, Hits("40:100@0"));
        Assert.Equal([38], kit.Actions.First(a => a.Name == red).Controls.Select(c => c.Note));
    }

    [Fact]
    public void PadEdits_NeverChangeProcessing()
    {
        var p = Profile.Load(Path.Combine(Sim.RepoRoot(), "profiles", "ghwor-5lane.json"));
        var kit = DrumKit.Load(p.DrumsPath);
        var before = p.ProcessorActions(kit).Select(a => $"{a.Name}:{string.Join(',', a.Controls.Select(c => c.Note))}").ToList();
        kit.AddZone(Index(PadPiece.Snare), 38);
        kit.CreatePad("Cowbell", PadKind.Percussion, 56);
        kit.RemoveZone(38);
        Assert.Equal(before, p.ProcessorActions(kit).Select(a => $"{a.Name}:{string.Join(',', a.Controls.Select(c => c.Note))}"));
    }
}
