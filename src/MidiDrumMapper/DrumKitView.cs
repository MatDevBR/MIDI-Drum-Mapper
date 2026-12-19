using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using MidiDrumMapper.Core;
using static MidiDrumMapper.Theme;

namespace MidiDrumMapper;

/// <summary>
/// The kit seen from above. Each piece lights on a strike: lane colour on a hit, red when every bound lane rejected it,
/// grey when the note is not mapped. Pieces are found by General MIDI drum note, which most e-drum modules use.
/// </summary>
sealed class DrumKitView : Viewbox
{
    private sealed record Piece(string Name, int[] Notes, double X, double Y, double W, double H, bool Cymbal);

    // Canvas 880 x 260, drummer at the bottom. Last piece = everything not listed (shows the note number).
    private static readonly Piece[] Pieces =
    [
        new("Crash", [49, 57], 120, 8, 150, 100, true),
        new("Splash / China", [55, 52], 300, 4, 110, 62, true),
        new("Ride", [51, 53, 59], 650, 10, 170, 110, true),
        new("Hi-hat", [42, 46], 14, 96, 130, 92, true),
        new("HH pedal", [44], 0, 198, 160, 58, false),
        new("Snare", [38, 37, 40], 180, 128, 110, 110, false),
        new("Tom 1", [48, 50], 320, 72, 105, 105, false),
        new("Tom 2", [45, 47], 455, 72, 105, 105, false),
        new("Floor tom", [41, 43], 580, 130, 125, 125, false),
        new("Kick", [35, 36], 340, 190, 180, 66, false),
        new("Other", [], 740, 170, 120, 70, false),
    ];

    private sealed class PieceUi
    {
        public required Shape Glow;
        public required TextBlock Lanes, Info;
        public DateTime FlashedAt = DateTime.MinValue;
    }

    private readonly PieceUi[] _ui;

    public DrumKitView()
    {
        Stretch = Stretch.Uniform;
        var canvas = new Canvas { Width = 880, Height = 260 };
        _ui = Pieces.Select(p => AddPiece(canvas, p)).ToArray();
        Child = canvas;
    }

    private static PieceUi AddPiece(Canvas canvas, Piece p)
    {
        bool round = p.Name is not ("HH pedal" or "Other" or "Kick");
        Shape Body() => round ? new Ellipse() : new Rectangle { RadiusX = 10, RadiusY = 10 };
        var body = Body();
        body.Fill = Card;
        body.Stroke = p.Cymbal ? Gold : Edge;
        body.StrokeThickness = 3;
        var glow = Body();
        glow.Opacity = 0;
        glow.Margin = new Thickness(3);

        var lanes = new TextBlock { FontSize = 12, Foreground = Dim, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = p.W - 14 };
        var info = new TextBlock { FontSize = 11, Foreground = Fg, TextAlignment = TextAlignment.Center };
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        text.Children.Add(new TextBlock { Text = p.Name, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Fg, TextAlignment = TextAlignment.Center });
        text.Children.Add(lanes);
        text.Children.Add(info);

        var grid = new Grid { Width = p.W, Height = p.H, Children = { body, glow, text } };
        Canvas.SetLeft(grid, p.X);
        Canvas.SetTop(grid, p.Y);
        canvas.Children.Add(grid);
        return new PieceUi { Glow = glow, Lanes = lanes, Info = info };
    }

    private static int IndexOf(int note)
    {
        int i = Array.FindIndex(Pieces, p => p.Notes.Contains(note));
        return i < 0 ? Pieces.Length - 1 : i;
    }

    /// <summary>Labels each piece with the lanes (and keys) its notes feed in the current profile.</summary>
    public void SetMapping(IReadOnlyList<ActionBinding> actions, IReadOnlyDictionary<string, string> keys)
    {
        for (int i = 0; i < Pieces.Length; i++)
        {
            var lanes = actions.Where(a => a.Controls.Any(c => IndexOf(c.Note) == i))
                .Select(a => Short(a.Name) + (keys.TryGetValue(a.Name, out var k) && k != "" ? $" · {k}" : ""))
                .ToList();
            _ui[i].Lanes.Text = lanes.Count == 0 ? "—" : string.Join("\n", lanes);
        }
    }

    /// <summary>5-LANE RED DRUM → RED DRUM.</summary>
    private static string Short(string action) => Friendly(action).Replace("5-LANE ", "").Replace("4-LANE ", "");

    /// <summary>Lights the piece for a strike (note message with velocity above 0).</summary>
    public void Show(UiEvent ev)
    {
        var ui = _ui[IndexOf(ev.Note)];
        string? hit = ev.Outcomes.Where(o => o.Result == HitResult.Hit).Select(o => o.Action).FirstOrDefault();
        ui.Glow.Fill = hit is not null ? LaneColor(hit) : ev.Outcomes.Length > 0 ? Bad : Dim;
        ui.Info.Text = $"note {ev.Note} · v{ev.Velocity}";
        ui.FlashedAt = DateTime.UtcNow;
    }

    public void Fade(DateTime now)
    {
        foreach (var ui in _ui)
            ui.Glow.Opacity = 0.85 * (1 - Math.Clamp((now - ui.FlashedAt).TotalMilliseconds / 400, 0, 1));
    }
}
