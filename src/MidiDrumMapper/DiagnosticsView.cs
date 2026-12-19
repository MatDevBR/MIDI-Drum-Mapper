using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using MidiDrumMapper.Core;
using static MidiDrumMapper.Theme;

namespace MidiDrumMapper;

/// <summary>Diagnostics page: counters, latency, session recording and the log.</summary>
sealed class DiagnosticsView : DockPanel
{
    private const int MaxLog = 300;
    private readonly Session _s;
    private readonly List<(TextBlock Value, Func<Stats, string> Read)> _tiles = [];
    private readonly TextBlock _sendFailures, _failureHint;
    private readonly Button _record;
    private readonly ListBox _log = new() { FontFamily = Mono, FontSize = 12, Background = Card, Foreground = Fg, BorderBrush = Edge };

    public DiagnosticsView(Session s)
    {
        _s = s;
        Margin = new Thickness(8, 4, 8, 8);
        _record = Btn("● Record session", (_, _) => ToggleRecording(), 150);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        bar.Children.Add(Pad(T("Diagnostics", 18, Fg, bold: true), right: 18));
        bar.Children.Add(Pad(_record));
        bar.Children.Add(Pad(Btn("Open sessions folder", (_, _) => OpenSessions(), 150)));
        bar.Children.Add(Pad(Btn("Reset counters", (_, _) => _s.Stats.Reset(), 120)));

        var tiles = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        Tile(tiles, "MIDI messages", x => x.Received.ToString());
        Tile(tiles, "Hits", x => x.Hits.ToString());
        Tile(tiles, "Releases", x => x.Releases.ToString());
        Tile(tiles, "Too weak (velocity)", x => x.BelowVelocity.ToString());
        Tile(tiles, "Debounce", x => x.Debounced.ToString());
        Tile(tiles, "Lane gate", x => x.ActionGate.ToString());
        Tile(tiles, "No release", x => x.NoEdge.ToString());
        Tile(tiles, "Not mapped", x => x.Unmapped.ToString());
        Tile(tiles, "Keys down / up", x => $"{x.KeysDown} / {x.KeysUp}");
        Tile(tiles, "Key conflicts", x => x.Conflicts.ToString());
        _sendFailures = Tile(tiles, "Send failures", x => x.SendFailures.ToString());
        Tile(tiles, "MIDI → key latency", x => x.LatencyText(), 300);
        _failureHint = T("Windows refused some keys. If the game runs as administrator, run MIDI Drum Mapper as administrator too.", 13, Bad);
        _failureHint.Visibility = Visibility.Collapsed;
        _failureHint.TextWrapping = TextWrapping.Wrap;

        var head = new StackPanel { Children = { bar, tiles, _failureHint, Pad(T("Log", 14, Dim, bold: true), top: 8, bottom: 4) } };
        SetDock(head, Dock.Top);
        Children.Add(head);
        Children.Add(_log);
    }

    private TextBlock Tile(Panel panel, string label, Func<Stats, string> read, double width = 150)
    {
        var value = T("0", 22, Fg, bold: true);
        panel.Children.Add(new Border
        {
            Width = width, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(10, 6, 10, 6), Background = Card, BorderBrush = Edge, BorderThickness = new Thickness(1),
            Child = new StackPanel { Children = { value, T(label, 12, Dim) } },
        });
        _tiles.Add((value, read));
        return value;
    }

    /// <summary>Call every ~250 ms.</summary>
    public void Refresh()
    {
        foreach (var (value, read) in _tiles) value.Text = read(_s.Stats);
        bool failed = Interlocked.Read(ref _s.Stats.SendFailures) > 0;
        _sendFailures.Foreground = failed ? Bad : Fg;
        _failureHint.Visibility = failed ? Visibility.Visible : Visibility.Collapsed;
        _record.Content = _s.RecordingPath is null ? "● Record session" : "■ Stop recording";
    }

    public void AddLog(string line)
    {
        _log.Items.Add($"{DateTime.Now:HH:mm:ss}  {line}");
        if (_log.Items.Count > MaxLog) _log.Items.RemoveAt(0);
        _log.ScrollIntoView(_log.Items[^1]);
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
