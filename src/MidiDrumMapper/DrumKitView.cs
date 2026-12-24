using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MidiDrumMapper.Core;
using static MidiDrumMapper.Theme;
using Path = System.Windows.Shapes.Path;

namespace MidiDrumMapper;

/// <summary>
/// The physical kit in front view: rack, mesh pads, rubber cymbals, hi-hat with its pedal, kick tower and module.
/// Input side only, so it stays neutral: a strike lights the pad light grey when accepted, red when too weak and amber
/// for a timing rejection; lane colours belong to the game output. Pads are found by the kit's pad notes (General MIDI
/// unless the kit lists its own); the module LED blinks on every MIDI message, including notes no pad knows.
/// Pads in use (bound or suggested notes, or struck once) are drawn in fixed places: rebuilt only by SetMapping
/// or when an unseen pad is struck, never per tick.
/// </summary>
sealed class DrumKitView : Viewbox
{
    private const double W = 720, H = 210, HExtra = 266, F = 200, LP = 176, RP = 590; // F: floor line; LP, RP: rack posts; HExtra: with the extra row
    private static readonly DoubleCollection Dashed = Frozen([4, 3]);
    private static DoubleCollection Frozen(double[] values) { var d = new DoubleCollection(values); d.Freeze(); return d; }

    private sealed class PieceUi
    {
        public readonly List<Shape> Glows = [];
        public TextBlock? Name;
        public Color Rest = DividerStrong.Color;
        // Mutable brushes shared by the pad's shapes: a strike changes their colour, never a Stroke (which re-measures).
        public readonly SolidColorBrush Rim = new(), Glow = new();
        public double Peak;
        public DateTime FlashedAt = DateTime.MinValue;
        public bool Lit;
    }

    private readonly Canvas _canvas = new() { Width = W, Height = H };
    private PieceUi?[] _ui = new PieceUi?[DrumKit.GeneralMidiPads.Count]; // one per pad, extras included
    private readonly HashSet<int> _struck = [], _selected = [];
    // Labels keep a readable size on screen when the kit is scaled down (narrow windows): set on resize, never per tick.
    private readonly List<(StackPanel Panel, TextBlock Name, TextBlock Sub, double Y)> _labels = [];
    private double _nameSize = 13, _subSize = 12;
    private Ellipse _led = new();
    private DateTime _ledAt = DateTime.MinValue;
    private bool _ledOn;
    private IReadOnlyList<KitPad> _pads = DrumKit.GeneralMidiPads;
    private IReadOnlySet<int> _mapped = new HashSet<int>(), _kitNotes = new HashSet<int>();
    private IReadOnlyDictionary<int, (string Lane, bool FromKit)> _suggested = new Dictionary<int, (string, bool)>();

    /// <summary>Raised with the index of the pad clicked in the kit's pad list (the ten pieces, then the extras).</summary>
    public event Action<int>? PadClicked;

    /// <summary>Canvas height over the plain kit's: above 1 while the extra row is drawn, so the kit keeps its size.</summary>
    public double HeightScale => _canvas.Height / H;

    public DrumKitView()
    {
        Stretch = Stretch.Uniform;
        Child = _canvas;
        Build();
    }

    /// <summary>
    /// pads: the kit's pads, in PadPiece order. mapped: notes bound in the profile's lanes. kitNotes: every note of the
    /// kit (any group), which decides the pads drawn. suggested: note to the lane it is suggested for.
    /// </summary>
    public void SetMapping(IReadOnlyList<KitPad> pads, IReadOnlySet<int> mapped, IReadOnlySet<int> kitNotes, IReadOnlyDictionary<int, (string Lane, bool FromKit)> suggested)
    {
        _pads = pads;
        _mapped = mapped;
        _kitNotes = kitNotes;
        _suggested = suggested;
        Build();
    }

    /// <summary>Pads drawn with a selection rim (accent); empty clears.</summary>
    public void Select(IEnumerable<int> pads)
    {
        _selected.Clear();
        _selected.UnionWith(pads);
        for (int i = 0; i < _ui.Length; i++) Rest(i);
    }

    private void Rest(int i)
    {
        if (_ui[i] is not { } ui || ui.Lit) return;
        ui.Rim.Color = _selected.Contains(i) ? Accent.Color : ui.Rest;
        if (ui.Name is not null) ui.Name.Foreground = _selected.Contains(i) ? Accent : Unmapped(i) ? Fg2 : Fg;
    }

    private bool Unmapped(int i) => !_pads[i].Notes.Any(_mapped.Contains);

    private bool Visible(int i) => _pads[i].Piece is PadPiece.HiHat or PadPiece.HhPedal or PadPiece.Snare or PadPiece.Kick
        || _struck.Contains(i) || _pads[i].Notes.Any(n => _kitNotes.Contains(n) || _suggested.ContainsKey(n));

    /// <summary>The piece (index in <see cref="PadPiece"/>) that sends the note, or -1.</summary>
    public int PadIndex(int note)
    {
        for (int i = 0; i < _pads.Count; i++) if (_pads[i].Notes.Contains(note)) return i;
        return -1;
    }

    /// <summary>Module LED: any MIDI message.</summary>
    public void Led()
    {
        _led.Fill = Good;
        _ledAt = DateTime.UtcNow;
        _ledOn = true;
    }

    /// <summary>Lights the pad for a strike (note with velocity above 0).</summary>
    public void Show(UiEvent ev)
    {
        int i = PadIndex(ev.Note);
        if (i < 0) return; // unknown pad: the LED and the SIGNAL strip say it
        if (_ui[i] is null) { _struck.Add(i); Build(); }
        var ui = _ui[i]!;
        (Brush color, double peak) = ev.Outcomes.Any(o => o.Result == HitResult.Hit) ? (Fg, 0.6)
            : ev.Outcomes.Length == 0 ? (Fg2, 0.35)
            : ev.Outcomes.Any(o => o.Result == HitResult.BelowVelocity) ? (Bad, 0.85) : (Warn, 0.85);
        ui.Glow.Color = ui.Rim.Color = ((SolidColorBrush)color).Color;
        ui.Peak = peak;
        ui.Lit = true;
        ui.FlashedAt = DateTime.UtcNow;
    }

    public void Fade(DateTime now)
    {
        if (_ledOn && (now - _ledAt).TotalMilliseconds > 120) { _led.Fill = Surface3; _ledOn = false; }
        for (int i = 0; i < _ui.Length; i++)
        {
            if (_ui[i] is not { Lit: true } ui) continue;
            double fade = Math.Clamp((now - ui.FlashedAt).TotalMilliseconds / 400, 0, 1);
            foreach (var g in ui.Glows) g.Opacity = ui.Peak * (1 - fade);
            if (fade >= 1) { ui.Lit = false; Rest(i); }
        }
    }


    /// <summary>
    /// The Viewbox scales the canvas to the room it gets: below about 0.85 (narrow windows) the labels grow in the canvas
    /// so they stay at least 11 px (name) and 10.5 px (notes) on screen. Resize only; the canvas size never changes, so
    /// this cannot loop.
    /// </summary>
    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        double scale = Math.Min(info.NewSize.Width / W, info.NewSize.Height / _canvas.Height);
        if (scale <= 0) return;
        double name = Math.Max(13, 11 / scale), sub = Math.Max(12, 10.5 / scale);
        if (name == _nameSize && sub == _subSize) return;
        (_nameSize, _subSize) = (name, sub);
        foreach (var (panel, n, s, y) in _labels)
        {
            n.FontSize = name;
            s.FontSize = sub;
            Canvas.SetTop(panel, y - name * 14 / 13);
        }
    }
    // ---------- drawing (port of the approved mockup, docs/design/DESIGN_SYSTEM.md "Bateria") ----------

    // Indices in the pads, in PadPiece order.
    private const int HiHat = 0, HhPedal = 1, Crash = 2, Splash = 3, Ride = 4, Snare = 5, Tom1 = 6, Tom2 = 7, FloorTom = 8, Kick = 9;

    /// <summary>
    /// A drummer's-seat view with a fixed place per pad: a curved rack on two posts, toms side by side over the kick tower,
    /// snare low on the left, floor tom on the right, cymbals on rack arms and the module clamped to the left post.
    /// Pads not in use leave their place empty, so nothing moves when a pad is struck for the first time.
    /// </summary>
    private void Build()
    {
        _canvas.Children.Clear();
        _labels.Clear();
        _ui = new PieceUi?[_pads.Count];
        var labels = new List<Action>(); // drawn last, over every shape
        void Label(int i, double x, double y, TextAlignment align = TextAlignment.Center, double width = 150) => labels.Add(() => AddLabel(i, x, y, align, width));

        // rack: curved bar, two posts with feet and clamps
        Add(new Path { Data = G($"M160,113 Q375,97 604,113"), Stroke = Surface3, StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }, 0, 0);
        Add(new Path { Data = G($"M160,111 Q375,95 604,111"), Stroke = DividerStrong, StrokeThickness = 1, Opacity = 0.55 }, 0, 0);
        Rod(LP, 104, LP, F, 5, -1.5, 0); Rod(RP, 104, RP, F, 5, -1.5, 0);
        Rod(LP - 18, F, LP + 18, F, 4); Rod(RP - 18, F, RP + 18, F, 4);

        // arms, under the pieces
        if (Visible(Crash)) Rod(LP, 106, 240, 52, 3, 0, -1);
        if (Visible(Ride)) Rod(RP, 106, 640, 74, 3, 0, -1);
        if (Visible(Splash)) Rod(468, 104, 494, 50, 3);
        Rod(214, 150, LP, 150, 3); // snare arm
        if (Visible(Tom1)) Rod(326, 100, 328, 106, 4);
        if (Visible(Tom2)) Rod(420, 100, 418, 106, 4);
        if (Visible(FloorTom)) Rod(566, 148, RP, 146, 3);
        Clamp(LP, 106, 10, 12); Clamp(RP, 106, 10, 12); Clamp(LP, 150, 8, 10);

        // module on the left post: display, two knobs, the LED
        Add(new Rectangle { Width = 48, Height = 28, RadiusX = 3, RadiusY = 3, Fill = Surface2, Stroke = DividerStrong, ToolTip = Tr("Drum module: the light blinks on every MIDI message") }, 152, 118);
        Add(new Rectangle { Width = 26, Height = 10, RadiusX = 1.5, RadiusY = 1.5, Fill = Bg, Stroke = Divider, IsHitTestVisible = false }, 157, 123);
        foreach (double kx in new[] { 160.0, 168.0 }) Add(new Ellipse { Width = 4.4, Height = 4.4, Fill = Surface3, Stroke = DividerStrong, StrokeThickness = 0.8, IsHitTestVisible = false }, kx - 2.2, 137.3);
        _led = Add(new Ellipse { Width = 5.2, Height = 5.2, Fill = Surface3, IsHitTestVisible = false }, 191 - 2.6, 128 - 2.6);

        // hi-hat: stand on a tripod, pedal at its foot, two cymbals
        const double hx = 96; // 8 px right of the mockup: the HH pedal label needs 80 px left of the tripod at 760 px windows
        Rod(hx, 64, hx, 78, 1.5); Rod(hx, 86, hx, 194, 3, -1, 0); Rod(hx, 176, hx - 14, F, 3); Rod(hx, 176, hx + 14, F, 3);
        var pedal = G($"M{hx - 11},{F} L{hx + 11},{F} L{hx + 8},{F - 15} L{hx - 8},{F - 15} Z");
        Piece(HhPedal, Add(new Path { Data = pedal, Fill = Surface2, StrokeLineJoin = PenLineJoin.Round }, 0, 0), rim: 1.5);
        Piece(HhPedal, Add(new Path { Data = pedal }, 0, 0), glow: true);
        Label(HhPedal, hx - 16, 180, TextAlignment.Right); // clear of the tripod leg
        Cymbal(HiHat, hx, 84, 36, bell: false); Cymbal(HiHat, hx, 78, 36);
        Label(HiHat, hx, 50);

        // kick tower: housing, round mesh pad, beater and pedal
        const double kx0 = 373;
        Rod(kx0 - 22, 188, kx0 - 30, F, 3); Rod(kx0 + 22, 188, kx0 + 30, F, 3);
        Piece(Kick, Add(new Rectangle { Width = 54, Height = 70, RadiusX = 6, RadiusY = 6, Fill = ShellFill, Stroke = DividerStrong, StrokeThickness = 1.5 }, kx0 - 27, 120));
        Piece(Kick, Oval(kx0, 153, 22, 22, HeadFill), rim: 1.75);
        Oval(kx0, 153, 17, 17, null, Divider);
        Piece(Kick, Oval(kx0, 153, 17, 17, null), glow: true);
        Add(new Line { X1 = kx0, Y1 = 190, X2 = kx0, Y2 = 170, Stroke = DividerStrong, StrokeThickness = 2, IsHitTestVisible = false }, 0, 0);
        Oval(kx0, 167, 4.5, 4.5, Surface3, DividerStrong);
        Add(new Path { Data = G($"M{kx0 - 12},{F} L{kx0 + 12},{F} L{kx0 + 9},{F - 11} L{kx0 - 9},{F - 11} Z"), Fill = Surface3, Stroke = DividerStrong, IsHitTestVisible = false }, 0, 0);
        Label(Kick, kx0 + 38, 148, TextAlignment.Left);

        Drum(Snare, 246, 136, 40, 12, 10); Label(Snare, 246, 176);
        if (Visible(Tom1)) { Drum(Tom1, 326, 80, 36, 11, 12); Label(Tom1, 326, 46); }
        if (Visible(Tom2)) { Drum(Tom2, 420, 80, 36, 11, 12); Label(Tom2, 420, 46); }
        if (Visible(FloorTom)) { Rod(492, 166, 486, F, 3); Rod(556, 166, 562, F, 3); Drum(FloorTom, 524, 138, 42, 13, 16); Label(FloorTom, 524, 183); }
        if (Visible(Crash)) { Cymbal(Crash, 244, 45, 50); Label(Crash, 244, 14); }
        if (Visible(Splash)) { Cymbal(Splash, 494, 46, 30); Label(Splash, 494, 20); }
        if (Visible(Ride)) { Cymbal(Ride, 650, 70, 56); Label(Ride, 650, 36); }

        // extra pads (third tom, second crash, cowbell): a row under the floor, in the order they were created
        int fixedCount = DrumKit.GeneralMidiPads.Count, extras = Math.Min(_pads.Count - fixedCount, DrumKit.MaxExtraPads);
        _canvas.Height = extras > 0 ? HExtra : H;
        if (extras > 0) Add(new Line { X1 = 12, Y1 = 204, X2 = W - 12, Y2 = 204, Stroke = Divider, IsHitTestVisible = false }, 0, 0);
        for (int k = 0; k < extras; k++)
        {
            int i = fixedCount + k;
            double x = 48 + 86 * k; // 86 px a pad, label centred under it: eight fit in 720
            switch (_pads[i].Kind)
            {
                case PadKind.Cymbal: Cymbal(i, x, 222, 24); break;
                case PadKind.Percussion:
                    Piece(i, Add(new Rectangle { Width = 26, Height = 16, RadiusX = 3, RadiusY = 3, Fill = ShellFill }, x - 13, 212), rim: 1.5);
                    Piece(i, Add(new Rectangle { Width = 26, Height = 16, RadiusX = 3, RadiusY = 3 }, x - 13, 212), glow: true);
                    break;
                default: Drum(i, x, 215, 22, 7, 8); break;
            }
            Label(i, x, 246, TextAlignment.Center, width: 84);
        }

        foreach (var label in labels) label();
        for (int i = 0; i < _ui.Length; i++) Rest(i);
    }

    private static Geometry G(FormattableString path)
    {
        var g = Geometry.Parse(FormattableString.Invariant(path));
        g.Freeze();
        return g;
    }

    private T Add<T>(T e, double x, double y) where T : UIElement
    {
        Canvas.SetLeft(e, x);
        Canvas.SetTop(e, y);
        _canvas.Children.Add(e);
        return e;
    }

    /// <summary>Ellipse centred on (cx, cy); no fill and no stroke make it a bare shape for Piece.</summary>
    private Ellipse Oval(double cx, double cy, double rx, double ry, Brush? fill, Brush? stroke = null) =>
        Add(new Ellipse { Width = 2 * rx, Height = 2 * ry, Fill = fill, Stroke = stroke, IsHitTestVisible = stroke is null }, cx - rx, cy - ry);

    /// <summary>Stand tube; (hx, hy) offsets a 1 px highlight that gives the tube some volume.</summary>
    private void Rod(double x1, double y1, double x2, double y2, double thickness, double hx = 0, double hy = 0)
    {
        _canvas.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = Surface3, StrokeThickness = thickness, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false });
        if (hx != 0 || hy != 0)
            _canvas.Children.Add(new Line { X1 = x1 + hx, Y1 = y1 + hy, X2 = x2 + hx, Y2 = y2 + hy, Stroke = DividerStrong, StrokeThickness = 1, Opacity = 0.55, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false });
    }

    private void Clamp(double cx, double cy, double w, double h) =>
        Add(new Rectangle { Width = w, Height = h, RadiusX = 2, RadiusY = 2, Fill = Surface3, Stroke = DividerStrong, IsHitTestVisible = false }, cx - w / 2, cy - h / 2);

    /// <summary>
    /// Registers a shape of pad i (clicks select the pad). rim: the outline that lights on a strike and shows selection,
    /// at that thickness, dashed while the pad has no note. glow: a fill that flashes.
    /// </summary>
    private Shape Piece(int i, Shape s, double rim = 0, bool glow = false, bool dash = true)
    {
        var ui = _ui[i] ??= new PieceUi { Rest = (_pads[i].Cymbal ? Bronze : Unmapped(i) ? DividerStrong : Muted).Color };
        if (rim > 0)
        {
            s.StrokeThickness = rim;
            s.Stroke = ui.Rim;
            if (dash && Unmapped(i)) s.StrokeDashArray = Dashed;
        }
        if (glow) { s.Fill = ui.Glow; s.Opacity = 0; ui.Glows.Add(s); }
        s.IsHitTestVisible = true;
        s.Cursor = Cursors.Hand;
        s.MouseLeftButtonDown += (_, e) => { PadClicked?.Invoke(i); e.Handled = true; };
        return s;
    }

    /// <summary>Mesh pad, three-quarter front: shell (fixed outline), hoop (the rim), mesh ring and a glow over the head.</summary>
    private void Drum(int i, double x, double y, double rx, double ry, double shell)
    {
        Piece(i, Add(new Path { Data = G($"M{x - rx},{y} L{x - rx},{y + shell} A{rx},{ry} 0 0 0 {x + rx},{y + shell} L{x + rx},{y}"), Fill = ShellFill, Stroke = DividerStrong, StrokeThickness = 1.5 }, 0, 0));
        Piece(i, Oval(x, y, rx, ry, HeadFill), rim: 1.75);
        Oval(x, y, rx - 5, ry - 2.5, null, Divider);
        Piece(i, Oval(x, y, rx - 5, ry - 2.5, null), glow: true);
    }

    /// <summary>Bronze-tinted cymbal: edge (the rim), groove ring, glow and the bell (the lower hi-hat has none).</summary>
    private void Cymbal(int i, double x, double y, double rx, bool bell = true)
    {
        double ry = Math.Max(3, Math.Round(rx * 0.13)), bx = Math.Round(rx * 0.2), by = Math.Max(2, ry - 2);
        Piece(i, Oval(x, y, rx, ry, BronzeTint), rim: 1.5);
        Oval(x, y - 0.5, Math.Round(rx * 0.62), Math.Max(2, ry - 2), null, BronzeGroove);
        Piece(i, Oval(x, y, rx, ry, null), glow: true);
        if (bell) Piece(i, Oval(x, y - 1 - by, bx, by, BronzeGroove), rim: 1, dash: false);
    }

    /// <summary>
    /// Name (13 SemiBold), then the notes bound, the suggested note ("GM 049?", or "049?" when the kit itself tells) or "not mapped" (12).
    /// y is the name's baseline; align says which side of x the text sits (Center: centred on x).
    /// </summary>
    private void AddLabel(int i, double x, double y, TextAlignment align, double maxWidth)
    {
        var pad = _pads[i];
        var bound = pad.Notes.Where(_mapped.Contains).ToList();
        int? suggested = pad.Notes.Where(_suggested.ContainsKey).Select(n => (int?)n).FirstOrDefault();
        var name = new TextBlock { Text = pad.Name, FontSize = _nameSize, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = pad.Name };
        var sub = new TextBlock { FontSize = _subSize, Foreground = Fg2, FontFamily = Mono };
        if (bound.Count > 0) sub.Text = string.Join(" ", bound.Select(n => n.ToString("000")));
        else if (suggested is { } n) { var (lane, fromKit) = _suggested[n]; sub.Text = fromKit ? $"{n:000}?" : $"GM {n:000}?"; sub.Foreground = Muted; sub.ToolTip = Tf($"{(fromKit ? Tr("Your kit") : Tr("General MIDI"))} suggests {n} for {lane}: not confirmed"); }
        else { sub.Text = Tr("not mapped"); sub.Foreground = Muted; sub.FontFamily = Ui; }
        name.TextAlignment = sub.TextAlignment = align;
        // At most maxWidth, never past the canvas edge (a panel outside it would catch clicks beside the kit).
        double width = Math.Min(maxWidth, align switch { TextAlignment.Left => W - x, TextAlignment.Right => x, _ => 2 * Math.Min(x, W - x) });
        var panel = new StackPanel { Width = width, Children = { name, sub }, Cursor = Cursors.Hand, Background = Brushes.Transparent };
        panel.MouseLeftButtonDown += (_, e) => { PadClicked?.Invoke(i); e.Handled = true; };
        Add(panel, align switch { TextAlignment.Left => x, TextAlignment.Right => x - width, _ => x - width / 2 }, y - _nameSize * 14 / 13);
        _labels.Add((panel, name, sub, y));
        (_ui[i] ??= new PieceUi { Rest = (pad.Cymbal ? Bronze : Unmapped(i) ? DividerStrong : Muted).Color }).Name = name;
    }
}
