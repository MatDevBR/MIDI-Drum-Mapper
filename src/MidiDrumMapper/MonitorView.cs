using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using MidiDrumMapper.Core;
using static MidiDrumMapper.Theme;

namespace MidiDrumMapper;

/// <summary>MIDI Monitor page: the last messages received and what the mapper did with each.</summary>
sealed class MonitorView : DockPanel
{
    private const int MaxLines = 500;
    // "N / 500 messages", built once: the count changes on every event.
    private static readonly string[] CountText = Enumerable.Range(0, MaxLines + 1).Select(i => Tf($"{i} / {MaxLines} messages")).ToArray();

    private readonly TailList _tail = new(MaxLines);
    private readonly Button _pause, _clear;
    private readonly TextBlock _count = T(CountText[0], 12, Muted), _state = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _badge = new() { CornerRadius = new CornerRadius(3), Padding = new Thickness(8, 2, 8, 2), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _empty = T(Tr("No MIDI messages yet. Hit a pad."), 13, Muted);
    private readonly long _t0;
    private readonly string _starPower;
    private bool _paused;
    private int _skipped;

    /// <summary>starPower: what the open profile's game calls it (Star Power or Overdrive).</summary>
    public MonitorView(long startTicks, string starPower)
    {
        _t0 = startTicks;
        _starPower = starPower.ToUpperInvariant();
        Margin = new Thickness(12, 0, 12, 10);
        _pause = Btn(Tr("Pause"), (_, _) => TogglePause(), 84);
        _clear = Btn(Tr("Clear"), (_, _) => { _tail.Clear(); Changed(); }, 72, variant: "Ghost");

        var bar = new DockPanel { Height = 40 };
        _badge.Child = _state;
        DockPanel.SetDock(_badge, Dock.Right);
        bar.Children.Add(_badge);
        bar.Children.Add(Pad(_pause));
        bar.Children.Add(Pad(_clear, right: 14));
        bar.Children.Add(_count);
        SetDock(bar, Dock.Top);
        Children.Add(bar);

        var header = new Grid { Height = 22, Margin = new Thickness(7, 0, 1, 0) }; // list border 1 + item padding 6
        string[] names = [Tr("time ms"), Tr("ch"), Tr("type"), Tr("note"), Tr("vel"), Tr("result")];
        for (int i = 0; i < names.Length; i++)
        {
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = i < MonitorColumns.Length ? new GridLength(MonitorColumns[i]) : new GridLength(1, GridUnitType.Star) });
            var label = T(names[i], 11, Muted);
            label.TextAlignment = i is 0 or 1 or 4 ? TextAlignment.Right : TextAlignment.Left;
            label.Margin = new Thickness(i is 2 or 5 ? 16 : 0, 0, 0, 0); // as in the row template
            Grid.SetColumn(label, i);
            header.Children.Add(label);
        }
        SetDock(header, Dock.Top);
        Children.Add(header);

        var list = _tail.List;
        var row = new FrameworkElementFactory(typeof(MonitorLine));
        row.SetBinding(ToolTipProperty, new System.Windows.Data.Binding()); // the row itself: ToString() runs only when the tooltip opens
        list.ItemTemplate = new DataTemplate { VisualTree = row };
        list.FontSize = 12;
        AutomationProperties.SetName(list, Tr("MIDI messages"));
        _empty.HorizontalAlignment = HorizontalAlignment.Center;
        _empty.IsHitTestVisible = false;
        Children.Add(new Grid { Children = { list, _empty } });
        Changed();
    }

    private void TogglePause()
    {
        _paused = !_paused;
        if (!_paused) _skipped = 0;
        _pause.Content = _paused ? Tr("Resume") : Tr("Pause");
        if (_paused) _pause.SetResourceReference(StyleProperty, "Primary"); else _pause.ClearValue(StyleProperty);
        Changed();
    }

    private void Changed()
    {
        int n = _tail.Count;
        _count.Text = CountText[Math.Min(n, MaxLines)];
        _empty.Visibility = n == 0 ? Visibility.Visible : Visibility.Collapsed;
        _empty.Text = _paused ? Tr("Paused. New messages are not kept until you resume.") : Tr("No MIDI messages yet. Hit a pad.");
        if (_paused)
        {
            _state.Text = _skipped == 0 ? Tr("PAUSED") : Tf($"PAUSED · {_skipped} not shown");
            _state.Foreground = Warn;
            _state.FontWeight = FontWeights.SemiBold;
            _badge.Background = WarnBadge;
        }
        else
        {
            _state.Text = Tr("● Live");
            _state.Foreground = Good;
            _state.FontWeight = FontWeights.Normal;
            _badge.Background = Brushes.Transparent;
        }
    }

    private static readonly SolidColorBrush WarnBadge = Hex("#2E2614");

    public void Add(UiEvent ev)
    {
        if (_paused)
        {
            // Unchanged: while paused, messages are not kept, only counted.
            ++_skipped;
            Changed();
            return;
        }
        int before = _tail.Count;
        _tail.Add(new MonitorRow(ev, _t0, _starPower));
        if (before < MaxLines) Changed();
    }
}

/// <summary>
/// One Monitor line. Built for every message, so it only keeps the event: the texts are made when the row is drawn
/// (virtualized list) and the full line only when its tooltip opens.
/// </summary>
sealed class MonitorRow(UiEvent ev, long t0, string starPower)
{
    private static readonly string[] Note3 = Enumerable.Range(0, 128).Select(i => i.ToString("000", CultureInfo.InvariantCulture)).ToArray();
    private static readonly string[] NoteNames = Enumerable.Range(0, 128).Select(i => " " + Velocity.NoteName(i)).ToArray();
    // Several windows (one per profile) run on their own threads. Star Power is not in it: its name depends on the profile.
    private static readonly ConcurrentDictionary<string, string> Lanes = new();

    private MidiMsg M => ev.Msg;
    private bool Release => M.IsNote && M.Velocity == 0;

    public string Time => ((M.Ticks - t0) * 1000.0 / Stopwatch.Frequency).ToString("F1", CultureInfo.InvariantCulture);
    public string Ch => Theme.Numbers[M.Channel & 127];
    public string Type => Session.TypeName(M.Type);
    public Brush TypeBrush => !M.IsNote ? Accent : Release ? Muted : Fg;
    public string Number => Note3[M.Data1 & 127];
    public string NoteName => M.IsNote ? NoteNames[M.Data1 & 127] : "";
    public string Vel => Theme.Numbers[(M.IsNote ? M.Velocity : M.Data2) & 127];
    public Brush VelBrush => (M.IsNote ? M.Velocity : M.Data2) == 0 ? Muted : Fg;

    /// <summary>Lanes the note reached (0 for CC and unmapped notes).</summary>
    public int LaneCount => ev.Outcomes.Length;
    /// <summary>Result text when no lane was reached: "value N", "not mapped", "release, not mapped".</summary>
    public string NoLane => !M.IsNote ? Tf($"value {M.Data2}") : Release ? Tr("release, not mapped") : Tr("not mapped");
    public Brush NoLaneBrush => M.IsNote ? Muted : Fg2;
    public Brush LaneBrush(int i) => LaneColor(ev.Outcomes[i].Action);
    public string LaneName(int i) => ev.Outcomes[i].Action.EndsWith("StarPower", StringComparison.Ordinal) ? starPower : Lanes.GetOrAdd(ev.Outcomes[i].Action, a => Tr(ActionText(a).Replace("5-LANE ", "").Replace("4-LANE ", "")));

    public string Result(int i)
    {
        string text = ev.Outcomes[i].Result switch
        {
            HitResult.Hit => Tr("HIT"),
            HitResult.Release => Tr("release"),
            HitResult.BelowVelocity => Tr("too weak"),
            HitResult.Debounced => Tr("debounce"),
            HitResult.ActionGate => Tr("lane gate"),
            HitResult.NoEdge => Tr("no release"),
            var r => r.ToString(),
        };
        return ev.Keys[i] is { } key ? $"{text} → {key}" : text;
    }

    public Brush ResultBrush(int i) => ev.Outcomes[i].Result switch
    {
        HitResult.Hit => Good,
        HitResult.BelowVelocity => Bad,
        HitResult.Release => Muted,
        _ => Warn, // debounce, lane gate, no release
    };

    /// <summary>The whole line, for the tooltip and screen readers when the result column is cut.</summary>
    public override string ToString()
    {
        string results = LaneCount == 0 ? NoLane : string.Join(",  ", Enumerable.Range(0, LaneCount).Select(i => $"{LaneName(i)}  {Result(i)}"));
        return $"{Time} ms   ch {Ch}   {Type}   {Number}{NoteName}   vel {Vel}\n{results}";
    }
}

/// <summary>
/// Draws one <see cref="MonitorRow"/> as glyph runs in the Monitor columns (Theme.MonitorColumns).
/// A row of TextBlocks cost ~15 KB and ~0.2 ms per TextBlock on every strike (measured); this draws the same row in one element.
/// </summary>
sealed class MonitorLine : FrameworkElement
{
    private const double Size = 12, RowHeight = 18, Inset = 16, Dot = 7;
    private static readonly GlyphTypeface Glyphs = LoadMono();
    private static readonly double Baseline = Math.Round((RowHeight - Glyphs.Height * Size) / 2 + Glyphs.Baseline * Size);

    private static GlyphTypeface LoadMono()
    {
        foreach (var name in new[] { "Cascadia Mono", "Consolas", "Courier New" })
            if (new Typeface(name).TryGetGlyphTypeface(out var g) && g.Win32FamilyNames.Values.Contains(name)) return g;
        new Typeface("Courier New").TryGetGlyphTypeface(out var any);
        return any;
    }

    public MonitorLine()
    {
        Height = RowHeight;
        DataContextChanged += (_, _) => InvalidateVisual(); // recycled container: same element, new message
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (DataContext is not MonitorRow r) return;
        double w = RenderSize.Width, dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // hit area for hover and tooltip
        var c = MonitorColumns;
        double x = c[0];
        Text(dc, r.Time, Muted, x - TextWidth(r.Time), x, dip);
        x += c[1]; Text(dc, r.Ch, Fg2, x - TextWidth(r.Ch), x, dip);
        Text(dc, r.Type, r.TypeBrush, x + Inset, x + c[2], dip);
        x += c[2]; Text(dc, r.NoteName, Fg2, Text(dc, r.Number, Fg, x, x + c[3], dip), x + c[3], dip);
        x += c[3] + c[4]; Text(dc, r.Vel, r.VelBrush, x - TextWidth(r.Vel), x, dip);

        x += Inset;
        double end = w - 4;
        if (r.LaneCount == 0) { Text(dc, r.NoLane, r.NoLaneBrush, x, end, dip); return; }
        for (int i = 0; i < Math.Min(2, r.LaneCount) && x + Dot < end; i++)
        {
            if (i > 0) x += 3 * TextWidth(" ");
            dc.DrawEllipse(r.LaneBrush(i), null, new Point(x + Dot / 2, RowHeight / 2), Dot / 2, Dot / 2);
            x = Text(dc, r.LaneName(i) + "  ", Fg2, x + Dot + 5, end, dip);
            x = Text(dc, r.Result(i), r.ResultBrush(i), x, end, dip);
        }
        if (r.LaneCount > 2) Text(dc, $"   +{r.LaneCount - 2}", Muted, x, end, dip);
    }

    private static ushort Glyph(char ch) =>
        Glyphs.CharacterToGlyphMap.TryGetValue(ch, out var g) ? g : Glyphs.CharacterToGlyphMap.TryGetValue('?', out g) ? g : (ushort)0;

    private static double TextWidth(string text)
    {
        double sum = 0;
        foreach (char ch in text) sum += Glyphs.AdvanceWidths[Glyph(ch)] * Size;
        return sum;
    }

    /// <summary>Draws text from x, cut with "…" at end; returns where the next text starts.</summary>
    private static double Text(DrawingContext dc, string text, Brush brush, double x, double end, double dip)
    {
        if (text.Length == 0 || x >= end) return x;
        var glyphs = new ushort[text.Length];
        var advances = new double[text.Length];
        double right = x;
        int n = 0;
        ushort ellipsis = Glyph('…');
        double ellipsisWidth = Glyphs.AdvanceWidths[ellipsis] * Size;
        for (; n < text.Length; n++)
        {
            ushort g = Glyph(text[n]);
            double a = Glyphs.AdvanceWidths[g] * Size;
            if (right + a > end) break;
            glyphs[n] = g; advances[n] = a; right += a;
        }
        if (n < text.Length) // cut: make room for the ellipsis
        {
            while (n > 0 && right + ellipsisWidth > end) right -= advances[--n];
            glyphs[n] = ellipsis; advances[n] = ellipsisWidth; right = end; n++;
        }
        if (n < glyphs.Length) { Array.Resize(ref glyphs, n); Array.Resize(ref advances, n); }
        dc.DrawGlyphRun(brush, new GlyphRun(Glyphs, 0, false, Size, (float)dip, glyphs, new Point(x, Baseline), advances, null, null, null, null, null, null));
        return right;
    }
}
