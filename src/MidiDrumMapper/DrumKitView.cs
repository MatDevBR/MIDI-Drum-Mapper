using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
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
        new("Splash / China", [55, 52], 292, 2, 152, 66, true),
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

    // Unmapped pieces: dashed outline instead of fading the whole piece, so the name stays readable.
    private static readonly DoubleCollection Dashed = Frozen([4, 3]);
    private static DoubleCollection Frozen(double[] values) { var d = new DoubleCollection(values); d.Freeze(); return d; }

    private sealed class PieceUi
    {
        public required Shape Body, Glow;
        public required TextBlock Name, Lanes, Info;
        public required Brush Rim;
        public DateTime FlashedAt = DateTime.MinValue;
        public bool Lit;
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
        Shape Body() => round ? new Ellipse() : new Rectangle { RadiusX = 8, RadiusY = 8 };
        var rim = p.Cymbal ? Bronze : DividerStrong;
        var body = Body();
        body.Fill = Surface2;
        body.Stroke = rim;
        body.StrokeThickness = p.Cymbal ? 2 : 1.5;
        var glow = Body();
        glow.Opacity = 0;
        glow.Margin = new Thickness(3);

        var name = new TextBlock { Text = p.Name, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Fg, TextAlignment = TextAlignment.Center };
        var lanes = new TextBlock { FontSize = 11, Foreground = Fg2, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = p.W - 14 };
        var info = new TextBlock { FontSize = 11, FontFamily = Mono, Foreground = Fg2, TextAlignment = TextAlignment.Center };
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        text.Children.Add(name);
        text.Children.Add(lanes);
        text.Children.Add(info);

        var grid = new Grid { Width = p.W, Height = p.H, Children = { body, glow, text } };
        Canvas.SetLeft(grid, p.X);
        Canvas.SetTop(grid, p.Y);
        canvas.Children.Add(grid);
        return new PieceUi { Body = body, Glow = glow, Name = name, Lanes = lanes, Info = info, Rim = rim };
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
            var lanes = actions.Where(a => a.Controls.Any(c => IndexOf(c.Note) == i)).ToList();
            var ui = _ui[i];
            ui.Lanes.Inlines.Clear();
            foreach (var a in lanes)
            {
                if (ui.Lanes.Inlines.Count > 0) ui.Lanes.Inlines.Add(new LineBreak());
                ui.Lanes.Inlines.Add(new Run("● ") { Foreground = LaneColor(a.Name) });
                ui.Lanes.Inlines.Add(new Run(Short(a.Name) + (keys.TryGetValue(a.Name, out var k) && k != "" ? $" · {k}" : "")));
            }
            if (lanes.Count == 0) ui.Lanes.Inlines.Add(new Run("not mapped") { Foreground = Muted });
            // "Other" is never dashed: it is where unknown notes show up.
            bool unmapped = lanes.Count == 0 && i < Pieces.Length - 1;
            ui.Body.StrokeDashArray = unmapped ? Dashed : null;
            ui.Name.Foreground = unmapped ? Fg2 : Fg;
        }
    }

    /// <summary>5-LANE RED DRUM → RED DRUM.</summary>
    private static string Short(string action) => Friendly(action).Replace("5-LANE ", "").Replace("4-LANE ", "");

    /// <summary>Lights the piece for a strike (note message with velocity above 0): fill glow plus a full-strength rim.</summary>
    public void Show(UiEvent ev)
    {
        var ui = _ui[IndexOf(ev.Note)];
        string? hit = ev.Outcomes.Where(o => o.Result == HitResult.Hit).Select(o => o.Action).FirstOrDefault();
        var color = hit is not null ? LaneColor(hit) : ev.Outcomes.Length > 0 ? Bad : Dim;
        ui.Glow.Fill = color;
        ui.Body.Stroke = color;
        ui.Lit = true;
        ui.Info.Text = $"note {ev.Note} · v{ev.Velocity}";
        ui.FlashedAt = DateTime.UtcNow;
    }

    public void Fade(DateTime now)
    {
        foreach (var ui in _ui)
        {
            double fade = Math.Clamp((now - ui.FlashedAt).TotalMilliseconds / 400, 0, 1);
            ui.Glow.Opacity = 0.85 * (1 - fade);
            if (ui.Lit && fade >= 1) { ui.Body.Stroke = ui.Rim; ui.Lit = false; } // rim back to its resting colour
        }
    }
}
