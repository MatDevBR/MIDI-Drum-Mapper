using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using MidiDrumMapper.Core;
using static MidiDrumMapper.Theme;

namespace MidiDrumMapper;

/// <summary>Diagnostics page: counters grouped by what they tell, latency, session recording and the log.</summary>
sealed class DiagnosticsView : DockPanel
{
    private const int MaxLog = 300, LogMinHeight = 120;
    private readonly Session _s;
    private readonly List<Counter> _counters = [];
    private readonly TextBlock _keys = Value(), _latency = Value(), _failureHint;
    private readonly Button _record;
    private readonly TextBlock _recState = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly UniformGrid _groups = new() { Columns = 4 };
    private readonly ScrollViewer _countersScroll;
    private readonly TailList _log = new(MaxLog);
    private long _down = -1, _up = -1;
    private string? _shownRecording = "";

    /// <summary>A counter and the colour it takes when it is not zero (zero is always Muted).</summary>
    private sealed class Counter(TextBlock value, Func<Stats, long> read, Brush hot, bool strong = false)
    {
        public long Last = -1;
        public void Refresh(Stats stats)
        {
            long n = read(stats);
            if (n == Last) return; // colours and text change only when the value does
            Last = n;
            value.Text = n.ToString("N0", Lang.Grouping);
            value.Foreground = n == 0 ? Muted : hot;
            value.FontWeight = strong && n > 0 ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    public DiagnosticsView(Session s)
    {
        _s = s;
        Margin = new Thickness(12, 0, 12, 10);

        // Bar: recording on the left (button + state), folder, reset on the right.
        _record = Btn(Tr("● Record session"), (_, _) => ToggleRecording(), 150);
        var bar = new Grid { Height = 40 };
        foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        Add(bar, Pad(_record, right: 12), 0);
        Add(bar, Pad(_recState, right: 12), 1);
        Add(bar, Pad(Btn(Tr("Open sessions folder"), (_, _) => OpenSessions(), 0, variant: "Ghost")), 2);
        Add(bar, Pad(Btn(Tr("Reset counters"), (_, _) => _s.Stats.Reset(), 0, variant: "Ghost"), right: 0), 3);
        SetDock(bar, Dock.Top);
        Children.Add(bar);

        _groups.Children.Add(Group(Tr("ACTIVITY"), null,
            Row(Tr("MIDI messages"), x => x.Received, Fg), Row(Tr("Hits"), x => x.Hits, Fg), Row(Tr("Releases"), x => x.Releases, Fg)));
        _groups.Children.Add(Group(Tr("REJECTIONS"), Help.Icon(Tr("rejections"), Help.Rejections, PlacementMode.Top),
            Row(Tr("Too weak (velocity)"), x => x.BelowVelocity, Bad), Row("Debounce", x => x.Debounced, Warn),
            Row(Tr("Lane gate"), x => x.ActionGate, Warn), Row(Tr("No release"), x => x.NoEdge, Warn)));
        _groups.Children.Add(Group(Tr("INTEGRITY"), Help.Icon(Tr("integrity"), Help.Integrity, PlacementMode.Top),
            Row(Tr("Send failures"), x => x.SendFailures, Bad, strong: true), Row(Tr("Key conflicts"), x => x.Conflicts, Warn),
            Row(Tr("Not mapped"), x => x.Unmapped, Warn), Line(Tr("Keys down / up"), _keys)));
        _latency.TextWrapping = TextWrapping.Wrap;
        _latency.HorizontalAlignment = HorizontalAlignment.Left;
        _latency.Margin = new Thickness(0, 2, 0, 0);
        _groups.Children.Add(Group(Tr("PERFORMANCE"), null, T(Tr("MIDI → key latency"), 12, Fg2), _latency));

        _countersScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false,
            Content = new Border { Background = Surface1, BorderBrush = Divider, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(16, 10, 16, 12), Child = _groups },
        };

        _failureHint = T(Tr("Windows refused some keys. If the game runs as administrator, run MIDI Drum Mapper as administrator too."), 12, Bad);
        _failureHint.Visibility = Visibility.Collapsed;
        _failureHint.TextWrapping = TextWrapping.Wrap;
        _failureHint.Margin = new Thickness(0, 8, 0, 0);

        var logHead = new DockPanel { Margin = new Thickness(0, 14, 0, 6) };
        var cap = T(Tf($"last {MaxLog} lines"), 11, Muted);
        DockPanel.SetDock(cap, Dock.Right);
        logHead.Children.Add(cap);
        logHead.Children.Add(T(Tr("Log"), 12, Fg2, bold: true));

        _log.List.SetResourceReference(ItemsControl.ItemTemplateProperty, "LogRow");
        _log.List.MinHeight = LogMinHeight;
        AutomationProperties.SetName(_log.List, Tr("Log"));

        var body = new Grid();
        foreach (var h in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star) })
            body.RowDefinitions.Add(new RowDefinition { Height = h });
        Grid.SetRow(_countersScroll, 0); Grid.SetRow(_failureHint, 1); Grid.SetRow(logHead, 2); Grid.SetRow(_log.List, 3);
        body.Children.Add(_countersScroll); body.Children.Add(_failureHint); body.Children.Add(logHead); body.Children.Add(_log.List);
        Children.Add(body);

        // Four groups side by side when they fit, else 2 x 2 (never 3 + 1); the counters never push the log under its minimum.
        SizeChanged += (_, _) => Fit();
        Refresh();
    }

    private void Fit()
    {
        _groups.Columns = ActualWidth >= 880 ? 4 : 2;
        // At most 260 px per group: on wide windows a label stays close to its value.
        double cell = (ActualWidth - 34) / _groups.Columns - 28; // counters border + padding 34, group gap 28
        foreach (FrameworkElement g in _groups.Children) g.Width = Math.Clamp(cell, 0, 260);
        double hint = _failureHint.Visibility == Visibility.Visible ? 44 : 0; // two wrapped lines + margin
        _countersScroll.MaxHeight = Math.Max(60, ActualHeight - 40 - hint - 34 - LogMinHeight); // bar 40, log header 34
    }

    private static void Add(Grid grid, UIElement e, int column) { Grid.SetColumn(e, column); grid.Children.Add(e); }

    private static TextBlock Value() => new() { FontFamily = Mono, FontSize = 13, Foreground = Muted, Text = "0", VerticalAlignment = VerticalAlignment.Center };

    private static StackPanel Group(string title, Button? help, params UIElement[] rows)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 28, 6), HorizontalAlignment = HorizontalAlignment.Left }; // width set in Fit()
        var head = new StackPanel { Orientation = Orientation.Horizontal, Children = { T(title, 11, Muted, bold: true) } };
        if (help is not null) head.Children.Add(help);
        head.Margin = new Thickness(0, 0, 0, 4);
        panel.Children.Add(head);
        foreach (var r in rows) panel.Children.Add(r);
        return panel;
    }

    private DockPanel Row(string label, Func<Stats, long> read, Brush hot, bool strong = false)
    {
        var value = Value();
        _counters.Add(new Counter(value, read, hot, strong));
        return Line(label, value);
    }

    private static DockPanel Line(string label, TextBlock value)
    {
        DockPanel.SetDock(value, Dock.Right);
        var text = T(label, 12, Fg2);
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        var row = new DockPanel { Height = 22, Children = { value, text } };
        value.Margin = new Thickness(12, 0, 0, 0);
        AutomationProperties.SetName(value, label);
        return row;
    }

    /// <summary>Call every ~250 ms.</summary>
    public void Refresh()
    {
        var stats = _s.Stats;
        foreach (var c in _counters) c.Refresh(stats);
        long down = Interlocked.Read(ref stats.KeysDown), up = Interlocked.Read(ref stats.KeysUp);
        if (down != _down || up != _up)
        {
            (_down, _up) = (down, up);
            _keys.Text = string.Create(Lang.Grouping, $"{down:N0} / {up:N0}");
            _keys.Foreground = down == 0 && up == 0 ? Muted : Fg;
        }
        string latency = stats.LatencyText(Tf);
        if (latency != _latency.Text) { _latency.Text = latency; _latency.Foreground = latency == "n/a" ? Muted : Fg; }

        var hint = Interlocked.Read(ref stats.SendFailures) > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_failureHint.Visibility != hint) { _failureHint.Visibility = hint; Fit(); }

        string? path = _s.RecordingPath;
        if (!ReferenceEquals(path, _shownRecording))
        {
            _shownRecording = path;
            _record.Content = path is null ? Tr("● Record session") : Tr("■ Stop recording");
            _recState.Inlines.Clear();
            if (path is null)
            {
                _recState.Inlines.Add(new System.Windows.Documents.Run(Tr("○ not recording")) { Foreground = Muted });
                _recState.ToolTip = null;
            }
            else
            {
                _recState.Inlines.Add(new System.Windows.Documents.Run(Tr("● REC  ")) { Foreground = Rec, FontWeight = FontWeights.SemiBold });
                _recState.Inlines.Add(new System.Windows.Documents.Run(System.IO.Path.GetFileName(path)) { Foreground = Fg2, FontFamily = Mono });
                _recState.ToolTip = path;
            }
        }
    }

    public void AddLog(string line) => _log.Add(new LogRow(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture), line, LogBrush(line)));

    /// <summary>
    /// Log colour from the start of the known messages only (every Log call in the app), never from a word found anywhere:
    /// a device or key name containing "error" stays neutral. Unknown messages are neutral.
    /// </summary>
    internal static Brush LogBrush(string line)
    {
        // Failures: Windows refused a key, the device cannot open or reports an error.
        if (Is(line, "SendInput failed for {0} {1}: {2}")
            || Is(line, "Cannot open MIDI device '{0}': {1} (is another program using it?)")
            || Is(line, "MIDI error message 0x{0:X8}")
            || Is(line, "The update wasn't installed. You still have version {0}.")) return Bad;
        // Attention: the input is gone or not there yet, a key overlapped, the hotkey is taken.
        if (Is(line, "MIDI device '{0}' disconnected.")
            || Is(line, "Waiting for a MIDI input matching '{0}'. Connect the kit, or pick another input in MIDI.")
            || Is(line, "CONFLICT {0} still down, hold extended")
            || Is(line, "Global hotkey {0} unavailable (used by another program). Use Enter in this window.")) return Warn;
        // Verbose trace: "DOWN Z", "UP   Z", "note  38 vel 100  ...".
        if (line.StartsWith("DOWN ", StringComparison.Ordinal) || line.StartsWith("UP   ", StringComparison.Ordinal)
            || (line.StartsWith("note ", StringComparison.Ordinal) && line.Length > 13 && string.CompareOrdinal(line, 8, " vel ", 0, 5) == 0)) return Muted;
        return Fg;

        // The message made from this text (as the log call has it, before translation): same start and same end.
        static bool Is(string line, string message)
        {
            string text = Tr(message);
            return line.StartsWith(text[..text.IndexOf('{')], StringComparison.Ordinal) && line.EndsWith(text[(text.LastIndexOf('}') + 1)..], StringComparison.Ordinal);
        }
    }

    private string SessionsDir => System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_s.Profile.FilePath)!, "..", "sessions"));

    private void ToggleRecording()
    {
        try
        {
            if (_s.RecordingPath is not null) _s.StopRecording();
            else
            {
                Directory.CreateDirectory(SessionsDir);
                _s.StartRecording(System.IO.Path.Combine(SessionsDir, $"{DateTime.Now:yyyyMMdd-HHmmss}.csv"));
            }
        }
        catch (IOException ex) { _s.Log(ex.Message); }
        Refresh();
    }

    private void OpenSessions()
    {
        Directory.CreateDirectory(SessionsDir);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{SessionsDir}\"") { UseShellExecute = true });
    }
}

/// <summary>One log line; the tooltip shows it whole when the column cuts it.</summary>
sealed record LogRow(string Time, string Text, Brush Brush)
{
    public override string ToString() => $"{Time}  {Text}";
}
