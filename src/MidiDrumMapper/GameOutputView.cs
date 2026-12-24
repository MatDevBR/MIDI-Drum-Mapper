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
/// What the game sees: a highway with one gem per lane at the strike line, the kick bar across it, and each lane's key.
/// Output side, so lane colours live here. Drum = rounded gem and key, cymbal = pointed gem and key; a 4 Lanes lane
/// fed by drum and cymbal keeps the drum gem with a cymbal tick; Pro Drums stacks the cymbal over the drum of its colour,
/// with its key in a second row. Star Power has no lane on a highway, so it is not drawn. Pending lanes: dashed amber gem (no note), "?" key (no key).
/// Drawn 1:1 at the output column's width (keys stay real 12 px text); rebuilt by Build only, never per tick.
/// </summary>
sealed class GameOutputView : Viewbox
{
    /// <summary>One lane's state for drawing.</summary>
    public readonly record struct LaneState(string Key, bool NoNote, bool NoKey);

    private const double H = 210, YTop = 4, YStrike = 110, YBase = 124, KeyRow = 134, KeyH = 22;
    private static readonly DoubleCollection Dashed = Frozen([3, 2]);
    private static DoubleCollection Frozen(double[] values) { var d = new DoubleCollection(values); d.Freeze(); return d; }

    private sealed class LaneUi
    {
        public required Shape Gem;
        public required Shape Key;
        public Shape? Column; // highway stripe lit with the gem (null for the kick)
        public Shape? Frame;  // selection frame
        public required Brush Color, Stroke;
        public DateTime FlashedAt = DateTime.MinValue;
        public bool Lit;
    }

    private readonly Canvas _canvas = new() { Height = H };
    private readonly Dictionary<int, LaneUi> _lanes = [];

    public event Action<int>? LaneClicked;

    public GameOutputView()
    {
        Stretch = Stretch.Uniform; // shrinks only when the window is too low for 210 px
        Child = _canvas;
    }

    /// <summary>width: the output column's width. layout null (Elite): no highway, only a note.</summary>
    public void Build(Layout? layout, IReadOnlyList<LaneState> lanes, double width)
    {
        _canvas.Children.Clear();
        _canvas.Width = width;
        _lanes.Clear();
        double W = width, X0 = 10, X1 = W - 10;
        if (layout is null)
        {
            Add(new TextBlock { Text = Tr("No highway for this group."), Foreground = Muted, FontSize = 12, Width = W, TextAlignment = TextAlignment.Center }, 0, YStrike - 10);
            return;
        }

        // Columns by colour, in layout order: a colour with a drum and a cymbal lane (Pro Drums) shares one column.
        var columns = new List<(int? Drum, int? Cym)>();
        var byColor = new Dictionary<Brush, int>();
        int kick = -1;
        for (int i = 0; i < layout.Lanes.Count; i++)
        {
            var lane = layout.Lanes[i];
            if (lane.Optional) continue;
            if (lane.Actions[0] == "Kick") { kick = i; continue; }
            var color = LaneColor(lane.Actions[0]);
            if (!byColor.TryGetValue(color, out int c)) { c = columns.Count; byColor[color] = c; columns.Add((null, null)); }
            columns[c] = lane.Cymbal ? (columns[c].Drum, i) : (i, columns[c].Cym);
        }
        bool stacked = columns.Any(c => c.Drum is not null && c.Cym is not null);
        int n = columns.Count;
        double inset = (X1 - X0) * 0.26, bw = (X1 - X0) / n, tw = (X1 - X0 - 2 * inset) / n;
        double Edge(double y, bool right) { double f = (y - YTop) / (YBase - YTop); return right ? X1 - inset * (1 - f) : X0 + inset * (1 - f); }

        // highway: a game screen in Bg, static beat lines, a lane-coloured foot under each column
        Add(new Path { Data = G($"M{X0 + inset},{YTop} L{X1 - inset},{YTop} L{X1},{YBase} L{X0},{YBase} Z"), Fill = Bg, Stroke = DividerStrong }, 0, 0);
        foreach (double y in new[] { 24.0, 46, 74 })
            Add(new Line { X1 = Edge(y, false), Y1 = y, X2 = Edge(y, true), Y2 = y, Stroke = Surface3, IsHitTestVisible = false }, 0, 0);
        var stripes = new Path[n];
        for (int c = 0; c < n; c++)
        {
            var color = LaneColor(layout.Lanes[columns[c].Drum ?? columns[c].Cym!.Value].Actions[0]);
            stripes[c] = Add(new Path
            {
                Data = G($"M{X0 + inset + tw * c},{YTop} L{X0 + inset + tw * (c + 1)},{YTop} L{X0 + bw * (c + 1)},{YBase} L{X0 + bw * c},{YBase} Z"),
                Fill = color, Opacity = 0, IsHitTestVisible = false,
            }, 0, 0);
            if (c > 0) Add(new Line { X1 = X0 + inset + tw * c, Y1 = YTop, X2 = X0 + bw * c, Y2 = YBase, Stroke = Divider, IsHitTestVisible = false }, 0, 0);
            Add(new Line { X1 = X0 + bw * c + 3, Y1 = YBase, X2 = X0 + bw * (c + 1) - 3, Y2 = YBase, Stroke = color, StrokeThickness = 3, Opacity = 0.75, IsHitTestVisible = false }, 0, 0);
        }

        if (kick >= 0)
        {
            var s = lanes[kick];
            var bar = Add(new Rectangle { Width = X1 - X0 - 4, Height = 4, RadiusX = 2, RadiusY = 2, Fill = LaneColor("Kick"), Opacity = 0.55 }, X0 + 2, YStrike - 2);
            if (s.NoNote) { bar.Fill = null; bar.Stroke = Warn; bar.StrokeDashArray = Dashed; bar.Opacity = 1; }
            double ky = stacked ? 186 : 174, kw = 64;
            var key = KeyCap(W / 2, ky, kw, s, hex: false);
            Add(new Rectangle { Width = kw, Height = 3, RadiusX = 1, RadiusY = 1, Fill = LaneColor("Kick"), Opacity = 0.8, IsHitTestVisible = false }, W / 2 - kw / 2, ky + 19);
            Hook(kick, bar, key);
            _lanes[kick] = new LaneUi { Gem = bar, Key = key, Color = LaneColor("Kick"), Stroke = DividerStrong };
            Tip(kick, layout, s, bar, key);
        }

        double keyW = Math.Min(32, bw - 8);
        for (int c = 0; c < n; c++)
        {
            double cx = X0 + bw * c + bw / 2, gw = bw - 10;
            foreach (var (lane, cymbalRow) in new[] { (columns[c].Drum, false), (columns[c].Cym, true) })
            {
                if (lane is not { } i) continue;
                var s = lanes[i];
                var color = LaneColor(layout.Lanes[i].Actions[0]);
                bool cymbal = layout.Lanes[i].Cymbal, tick = layout.Lanes[i].Actions.Count > 1;
                bool upper = stacked && cymbalRow && columns[c].Drum is not null; // Pro Drums: cymbal gem above, key in the second row
                double gy = YStrike - (upper ? 28 : 0), ky = KeyRow + (upper ? 26 : 0);
                Shape gem = cymbal ? new Path { Data = Hex(cx, gy, gw, 18, 6) } : new Rectangle { Width = gw, Height = 18, RadiusX = 5, RadiusY = 5 };
                gem.Fill = Bg;
                gem.Stroke = s.NoNote ? Warn : color;
                gem.StrokeThickness = 2;
                if (s.NoNote) gem.StrokeDashArray = Dashed;
                if (gem is Path) Add(gem, 0, 0); else Add(gem, cx - gw / 2, gy - 9);
                if (tick) // 4 Lanes: the cymbal of this colour feeds this lane too
                    Add(new Path { Data = G($"M{cx - 5},{gy - 13} L{cx},{gy - 17} L{cx + 5},{gy - 13}"), Stroke = color, StrokeThickness = 1.5, IsHitTestVisible = false }, 0, 0);
                var key = KeyCap(cx, ky, keyW, s, hex: cymbal);
                if ((s.NoNote || s.NoKey) && !stacked)
                    Add(new TextBlock { Text = "!", Foreground = Warn, FontSize = 11, FontWeight = FontWeights.SemiBold, Width = 30, TextAlignment = TextAlignment.Center }, cx - 15, ky + 23);
                double top = gy - 9 - (tick ? 12 : 5), bottom = ky + KeyH + 4;
                var frame = Add(new Rectangle { Width = gw + 8, Height = bottom - top, RadiusX = 4, RadiusY = 4, Stroke = Accent, Visibility = Visibility.Collapsed, IsHitTestVisible = false }, cx - gw / 2 - 4, top);
                Hook(i, gem, key);
                _lanes[i] = new LaneUi { Gem = gem, Key = key, Column = stripes[c], Frame = frame, Color = color, Stroke = DividerStrong };
                Tip(i, layout, s, gem, key);
            }
        }
    }

    private static Geometry Hex(double cx, double cy, double w, double h, double point) =>
        G($"M{cx - w / 2},{cy} L{cx - w / 2 + point},{cy - h / 2} L{cx + w / 2 - point},{cy - h / 2} L{cx + w / 2},{cy} L{cx + w / 2 - point},{cy + h / 2} L{cx - w / 2 + point},{cy + h / 2} Z");

    private static void Tip(int i, Layout layout, LaneState s, params FrameworkElement[] targets)
    {
        string tip = (s.NoKey ? Tf($"{layout.Lanes[i].Name}: key missing") : Tf($"{layout.Lanes[i].Name}: key {s.Key}")) + (s.NoNote ? Tr(", no note bound") : "");
        foreach (var t in targets) t.ToolTip = tip;
    }

    /// <summary>Key centred on cx, shaped like its gem: rounded for a drum, pointed (hex) for a cymbal.</summary>
    private Shape KeyCap(double cx, double y, double w, LaneState s, bool hex)
    {
        Shape cap = hex ? Add(new Path { Data = Hex(cx, y + KeyH / 2, w + 4, KeyH, 5) }, 0, 0)
            : Add(new Rectangle { Width = w, Height = KeyH, RadiusX = 4, RadiusY = 4 }, cx - w / 2, y);
        cap.Fill = Surface2;
        cap.Stroke = s.NoKey ? Warn : new SolidColorBrush(DividerStrong.Color); // own brush: Light/Fade change its colour
        if (s.NoKey) cap.StrokeDashArray = Dashed;
        Add(new TextBlock
        {
            Text = s.NoKey ? "?" : s.Key, FontFamily = Mono, FontSize = 12, Foreground = s.NoKey ? Warn : Fg,
            Width = w, TextAlignment = TextAlignment.Center, IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis,
        }, cx - w / 2, y + 3);
        return cap;
    }

    private void Hook(int lane, params Shape[] shapes)
    {
        foreach (var s in shapes)
        {
            s.Cursor = Cursors.Hand;
            s.MouseLeftButtonDown += (_, e) => { LaneClicked?.Invoke(lane); e.Handled = true; };
        }
    }

    /// <summary>A hit sent to this lane.</summary>
    public void Light(int lane)
    {
        if (!_lanes.TryGetValue(lane, out var ui)) return;
        if (ui.Column is null) ui.Gem.Opacity = 1; else ui.Gem.Fill = ui.Color;
        KeyColor(ui, ui.Color); // a missing key stays amber
        if (ui.Column is not null) ui.Column.Opacity = 0.2;
        ui.Lit = true;
        ui.FlashedAt = DateTime.UtcNow;
    }

    public void Fade(DateTime now)
    {
        foreach (var ui in _lanes.Values)
        {
            if (!ui.Lit) continue;
            double fade = Math.Clamp((now - ui.FlashedAt).TotalMilliseconds / 400, 0, 1);
            if (ui.Column is not null) ui.Column.Opacity = 0.2 * (1 - fade);
            if (fade < 1) continue;
            ui.Lit = false;
            if (ui.Column is null) { if (ui.Gem.Stroke is null) ui.Gem.Opacity = 0.55; } else ui.Gem.Fill = Bg;
            KeyColor(ui, ui.Stroke);
        }
    }

    /// <summary>Key outline colour through its own brush: changing a Stroke would re-measure the shape on every strike.</summary>
    private static void KeyColor(LaneUi ui, Brush color) { if (ui.Key.Stroke is SolidColorBrush { IsFrozen: false } b) b.Color = ((SolidColorBrush)color).Color; }

    /// <summary>Lanes framed in accent; empty clears.</summary>
    public void Select(IReadOnlySet<int> lanes)
    {
        foreach (var (i, ui) in _lanes)
        {
            if (ui.Frame is not null) ui.Frame.Visibility = lanes.Contains(i) ? Visibility.Visible : Visibility.Collapsed;
            else KeyColor(ui, lanes.Contains(i) ? Accent : ui.Stroke); // kick: key outline
        }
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
}
