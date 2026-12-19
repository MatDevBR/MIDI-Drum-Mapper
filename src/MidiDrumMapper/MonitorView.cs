using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using MidiDrumMapper.Core;
using static MidiDrumMapper.Theme;

namespace MidiDrumMapper;

/// <summary>MIDI Monitor page: the last messages received and what the mapper did with each.</summary>
sealed class MonitorView : DockPanel
{
    private const int MaxLines = 500;
    private readonly ListBox _list = new() { FontFamily = Mono, FontSize = 12, Background = Card, Foreground = Fg, BorderBrush = Edge };
    private readonly Button _pause;
    private readonly long _t0;
    private bool _paused;
    private int _skipped;

    public MonitorView(long startTicks)
    {
        _t0 = startTicks;
        Margin = new Thickness(8, 4, 8, 8);
        _pause = Btn("Pause", (_, _) => TogglePause(), 110);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        bar.Children.Add(Pad(T("MIDI Monitor", 18, Fg, bold: true), right: 18));
        bar.Children.Add(Pad(_pause));
        bar.Children.Add(Pad(Btn("Clear", (_, _) => _list.Items.Clear(), 80)));
        bar.Children.Add(T($"last {MaxLines} messages", 12, Dim));
        var header = new TextBlock { FontFamily = Mono, FontSize = 12, Foreground = Dim, Margin = new Thickness(6, 0, 0, 2),
            Text = $"{"time ms",10}  ch  {"type",-7} {"note",-9} {"vel",3}  result" };
        SetDock(bar, Dock.Top);
        SetDock(header, Dock.Top);
        Children.Add(bar);
        Children.Add(header);
        Children.Add(_list);
    }

    private void TogglePause()
    {
        _paused = !_paused;
        if (!_paused) _skipped = 0;
        _pause.Content = _paused ? "Resume" : "Pause";
    }

    public void Add(UiEvent ev)
    {
        if (_paused)
        {
            _pause.Content = $"Resume ({++_skipped} new)";
            return;
        }
        var m = ev.Msg;
        string note = m.IsNote ? $"{m.Data1,3} {Velocity.NoteName(m.Data1),-5}" : $"{m.Data1,3} {"",-5}";
        string result = !m.IsNote ? $"value {m.Data2}"
            : ev.Outcomes.Length == 0 ? (m.Velocity == 0 ? "release, not mapped" : "not mapped")
            : string.Join(", ", ev.Outcomes.Select((o, i) => $"{Friendly(o.Action)}: {o.Result}{(ev.Keys[i] is { } k ? $" → {k}" : "")}"));
        double ms = (m.Ticks - _t0) * 1000.0 / Stopwatch.Frequency;
        _list.Items.Add(string.Create(CultureInfo.InvariantCulture,
            $"{ms,10:F1}  {m.Channel,2}  {Session.TypeName(m.Type),-7} {note} {m.Velocity,3}  {result}"));
        if (_list.Items.Count > MaxLines) _list.Items.RemoveAt(0);
        _list.ScrollIntoView(_list.Items[^1]);
    }
}
