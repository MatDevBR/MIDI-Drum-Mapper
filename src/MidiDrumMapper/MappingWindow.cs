using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MidiDrumMapper.Core;

namespace MidiDrumMapper;

/// <summary>
/// YARG-style mapping screen: one card per action, hit a pad to bind it, live value and verdict per note,
/// min velocity and debounce per note. Edits apply live; Save writes the drum kit and the game profile.
/// Code-only WPF (no XAML) on its own STA thread.
/// </summary>
sealed partial class MappingWindow : Window
{
    /// <summary>Shows the window until it closes. Returns the profile the user switched to, or null.</summary>
    public static string? Run(Session session) => OnSta(() =>
    {
        // ShowDialog, not Application.Run: only one Application may exist per process, and each profile gets a window
        var w = new MappingWindow(session);
        w.ShowDialog();
        Dispatcher.CurrentDispatcher.InvokeShutdown();
        return w._next;
    });

    /// <summary>Runs f on a new STA thread (WPF windows and file dialogs need one) and rethrows its exception here.</summary>
    public static T OnSta<T>(Func<T> f)
    {
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() => { try { result = f(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
        return result;
    }

    private static readonly Brush Bg = Hex("#0A1421"), Card = Hex("#0E1D2E"), Header = Hex("#123A63"), Edge = Hex("#1B3350"),
        Accent = Hex("#35C6F4"), Fg = Brushes.White, Dim = Hex("#8FA3B8"), Good = Hex("#2ECC71"), Bad = Hex("#E74C3C"), Off = Hex("#7A1F1F");
    private const double BarWidth = 220;

    private sealed class NoteRow
    {
        public required Rectangle Bar;
        public required Ellipse Dot;
        public required TextBlock Verdict;
        public required int MinVelocity;
        public DateTime FlashedAt = DateTime.MinValue;
    }

    private readonly Session _s;
    private readonly StackPanel _cards = new();
    private readonly TextBlock _device = T("", 14), _lastMidi = T("Last MIDI: -", 13, Dim), _stats = T("", 12, Dim),
        _hold = T("", 14), _status = T("", 13, Accent);
    private readonly Button _output, _record, _save;
    private readonly Dictionary<(string Action, int Note), NoteRow> _rows = [];
    private (string Action, int? Replace)? _learn;
    private bool _dirty;
    private DateTime _lastStats;
    private string? _next;
    private readonly ComboBox _profiles = Combo(170), _devices = Combo(190), _channels = Combo(70);
    private bool _filling; // true while combo items are rebuilt: ignore SelectionChanged

    private MappingWindow(Session s)
    {
        _s = s;
        _s.UiAttached = true;
        Title = "MIDI Drum Mapper";
        Width = 760; Height = 900; MinWidth = 640;
        Background = Bg;
        FontFamily = new FontFamily("Segoe UI");

        _output = Btn("", (_, _) => _s.Toggle(), 150);
        _output.FontWeight = FontWeights.Bold;
        _record = Btn("● Record session", (_, _) => ToggleRecording(), 150);
        _save = Btn("Save", (_, _) => Save(), 90);

        var top = new WrapPanel { Margin = new Thickness(12, 10, 12, 4) };
        top.Children.Add(Pad(T("Profile", 13, Dim), right: 4));
        top.Children.Add(Pad(_profiles, right: 6));
        top.Children.Add(Pad(T(_s.Profile.Group.ToString(), 14, Dim), right: 18));
        top.Children.Add(Pad(T("MIDI", 13, Dim), right: 4));
        top.Children.Add(Pad(_devices, right: 4));
        top.Children.Add(Pad(_channels, right: 10));
        top.Children.Add(Pad(_device, right: 18));
        FillProfiles();
        FillDevices();
        _channels.Items.Add("All");
        for (int ch = 1; ch <= 16; ch++) _channels.Items.Add($"ch {ch}");
        _channels.SelectedIndex = _s.Kit.Channel ?? 0;
        _profiles.SelectionChanged += (_, _) => SwitchProfile();
        _devices.DropDownOpened += (_, _) => FillDevices();
        _devices.SelectionChanged += (_, _) => SetDevice();
        _channels.SelectionChanged += (_, _) => SetDevice();
        if (_s.DryRun) top.Children.Add(Pad(new Border { Background = Hex("#7D5A00"), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2), Child = T("DRY RUN", 12, Fg, bold: true) }, right: 12));
        var bar = new WrapPanel { Margin = new Thickness(12, 4, 12, 4) };
        bar.Children.Add(Pad(_output));
        bar.Children.Add(Pad(T("Hold", 14, Dim), right: 4));
        bar.Children.Add(Pad(Btn("−", (_, _) => { _s.SetHold(_s.HoldMs - 1); _dirty = true; }, 32), right: 2));
        bar.Children.Add(Pad(_hold, right: 2));
        bar.Children.Add(Pad(Btn("+", (_, _) => { _s.SetHold(_s.HoldMs + 1); _dirty = true; }, 32)));
        bar.Children.Add(Pad(_record));
        bar.Children.Add(Pad(_save));

        var head = new StackPanel();
        head.Children.Add(top);
        head.Children.Add(bar);
        head.Children.Add(Pad(_lastMidi, left: 14));
        head.Children.Add(Pad(_status, left: 14));
        var foot = Pad(_stats, left: 14);

        var root = new DockPanel();
        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(foot, Dock.Bottom);
        root.Children.Add(head);
        root.Children.Add(foot);
        root.Children.Add(new ScrollViewer { Content = _cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(8, 4, 8, 4) });
        Content = root;

        BuildCards();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && _learn is not null) { _learn = null; _status.Text = "Learning cancelled."; } };
        new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Normal, (_, _) => Tick(), Dispatcher).Start();
    }

    // ---------- cards ----------

    private void BuildCards()
    {
        _cards.Children.Clear();
        _rows.Clear();
        var order = _s.Profile.Keys.Keys.ToList();
        foreach (var a in _s.Actions.OrderBy(a => order.IndexOf(a.Name) is var i && i < 0 ? int.MaxValue : i))
            _cards.Children.Add(ActionCard(a));
    }

    private UIElement ActionCard(ActionBinding a)
    {
        var keyBox = new TextBox { Text = _s.Profile.Keys.GetValueOrDefault(a.Name, ""), Width = 100, FontSize = 14, Background = Card, Foreground = Fg, BorderBrush = Accent, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Keyboard key: A-Z, Space, Backspace, D0-D9, F1... Empty = no key." };
        keyBox.LostFocus += (_, _) => SetKey(a.Name, keyBox);
        keyBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) SetKey(a.Name, keyBox); };

        var header = new DockPanel { Background = Header };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6) };
        right.Children.Add(Pad(T("Key", 13, Dim), right: 4));
        right.Children.Add(Pad(keyBox));
        right.Children.Add(Btn("+ Add (hit a pad)", (_, _) => StartLearn(a.Name, null), 140));
        DockPanel.SetDock(right, Dock.Right);
        header.Children.Add(right);
        header.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                new Rectangle { Width = 6, Fill = LaneColor(a.Name) },
                Pad(T(Friendly(a.Name), 18, Fg, bold: true), left: 10, top: 8),
            },
        });

        var body = new StackPanel { Background = Card };
        if (a.Controls.Count == 0) body.Children.Add(Pad(T("No note bound. Click \"+ Add\" and hit a pad.", 13, Dim), left: 16, top: 10, bottom: 10));
        foreach (var c in a.Controls) body.Children.Add(NoteRowUi(a, c));

        return new Border { Margin = new Thickness(0, 0, 0, 10), BorderBrush = Edge, BorderThickness = new Thickness(1), Child = new StackPanel { Children = { header, body } } };
    }

    private UIElement NoteRowUi(ActionBinding a, ControlBinding c)
    {
        var grid = new Grid { Margin = new Thickness(16, 8, 12, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        void Row(int r, UIElement label, UIElement content)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(label, r); Grid.SetRow(content, r); Grid.SetColumn(content, 1);
            grid.Children.Add(label); grid.Children.Add(content);
        }

        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(Pad(Btn("● Re-learn", (_, _) => StartLearn(a.Name, c.Note), 90)));
        title.Children.Add(Btn("Delete", (_, _) => RemoveNote(a.Name, c.Note), 70, Bad));
        Row(0, T($"Note {c.Note:000} ({Velocity.NoteName(c.Note)})", 15, Fg, bold: true), title);

        var barBg = new Grid { Width = BarWidth, Height = 10, HorizontalAlignment = HorizontalAlignment.Left, Background = Edge, Margin = new Thickness(0, 8, 0, 8) };
        var fill = new Rectangle { Fill = Accent, Width = 0, HorizontalAlignment = HorizontalAlignment.Left };
        var marker = new Rectangle { Fill = Fg, Width = 2, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(BarWidth * c.MinVelocity / 127, 0, 0, 0) };
        barBg.Children.Add(fill); barBg.Children.Add(marker);
        var dot = new Ellipse { Width = 18, Height = 18, Fill = Edge, Margin = new Thickness(14, 0, 8, 0) };
        var verdict = T("", 14, Dim, bold: true);
        Row(1, Pad(T("Current value", 14, Dim), top: 6), new StackPanel { Orientation = Orientation.Horizontal, Children = { barBg, dot, verdict } });
        _rows[(a.Name, c.Note)] = new NoteRow { Bar = fill, Dot = dot, Verdict = verdict, MinVelocity = c.MinVelocity };

        string yarg = c.YargPressPoint is null ? $"YARG ≈ {c.MinVelocity / 127f:0.0000000}" : $"YARG {c.YargPressPoint}";
        var yargText = T(yarg, 12, Dim);
        Row(2, Pad(T("Min velocity", 14, Dim), top: 6), SliderBox(c.MinVelocity, 1, 127, yargText, v =>
        {
            marker.Margin = new Thickness(BarWidth * v / 127, 0, 0, 0);
            _rows[(a.Name, c.Note)].MinVelocity = v;
            yargText.Text = $"YARG ≈ {v / 127f:0.0000000}";
            UpdateNote(a.Name, c.Note, x => x with { MinVelocity = v, YargPressPoint = null });
        }));
        Row(3, Pad(T("Debounce (ms)", 14, Dim), top: 6), SliderBox((int)c.DebounceMs, 0, 200, T("mode Press", 12, Dim),
            v => UpdateNote(a.Name, c.Note, x => x with { DebounceMs = v })));
        return new Border { BorderBrush = Edge, BorderThickness = new Thickness(0, 1, 0, 0), Child = grid };
    }

    private UIElement SliderBox(int value, int min, int max, UIElement extra, Action<int> changed)
    {
        var slider = new Slider { Minimum = min, Maximum = max, Value = value, Width = BarWidth, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
        var box = new TextBox { Text = value.ToString(), Width = 52, FontSize = 14, Margin = new Thickness(14, 4, 10, 4), Background = Card, Foreground = Fg, BorderBrush = Accent };
        slider.ValueChanged += (_, e) =>
        {
            box.Text = ((int)e.NewValue).ToString();
            changed((int)e.NewValue);
        };
        void Commit()
        {
            if (int.TryParse(box.Text, out var v)) slider.Value = Math.Clamp(v, min, max);
            box.Text = ((int)slider.Value).ToString();
        }
        box.LostFocus += (_, _) => Commit();
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Commit(); };
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { slider, box, extra } };
    }

    // ---------- edits ----------

    private void UpdateAction(string action, Func<ActionBinding, ActionBinding> edit)
    {
        int i = _s.Kit.Actions.FindIndex(a => a.Name == action);
        _s.Kit.Actions[i] = edit(_s.Kit.Actions[i]);
        _dirty = true;
        _s.Apply();
    }

    private void UpdateNote(string action, int note, Func<ControlBinding, ControlBinding> edit) =>
        UpdateAction(action, a => a with { Controls = a.Controls.Select(c => c.Note == note ? edit(c) : c).ToList() });

    private void RemoveNote(string action, int note)
    {
        UpdateAction(action, a => a with { Controls = a.Controls.Where(c => c.Note != note).ToList() });
        _status.Text = $"Note {note} removed from {Friendly(action)}.";
        BuildCards();
    }

    private void StartLearn(string action, int? replace)
    {
        _learn = (action, replace);
        _status.Text = $"Hit the pad for {Friendly(action)}{(replace is null ? "" : $" (replaces note {replace})")}...  Esc cancels.";
    }

    private void Learn(int note)
    {
        var (action, replace) = _learn!.Value;
        _learn = null;
        var a = _s.Kit.Actions.First(x => x.Name == action);
        if (a.Controls.Any(c => c.Note == note && c.Note != replace))
        {
            _status.Text = $"Note {note} is already in {Friendly(action)}.";
            return;
        }
        // A new note copies the action's first note's filters, else YARG's defaults.
        var template = a.Controls.FirstOrDefault() ?? new ControlBinding(note, 1, null, YargBindsImporter.DefaultControlDebounceMs, DebounceMode.Press);
        UpdateAction(action, x => x with
        {
            Controls = replace is null
                ? [.. x.Controls, template with { Note = note }]
                : x.Controls.Select(c => c.Note == replace ? c with { Note = note } : c).ToList(),
        });
        _status.Text = $"Note {note} ({Velocity.NoteName(note)}) → {Friendly(action)}.";
        BuildCards();
    }

    private void SetKey(string action, TextBox box)
    {
        string name = box.Text.Trim();
        var keys = _s.Profile.Keys;
        string? old = keys.GetValueOrDefault(action);
        if (name == (old ?? "")) return;
        keys[action] = name;
        try
        {
            _s.Apply();
            box.BorderBrush = Accent;
            _dirty = true;
        }
        catch (InvalidDataException ex)
        {
            if (old is null) keys.Remove(action); else keys[action] = old;
            box.BorderBrush = Bad;
            _status.Text = ex.Message;
        }
    }

    private void ToggleRecording()
    {
        try
        {
            if (_s.RecordingPath is not null) { _s.StopRecording(); return; }
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_s.Profile.FilePath)!, "..", "sessions");
            Directory.CreateDirectory(dir);
            _s.StartRecording(System.IO.Path.Combine(dir, $"{DateTime.Now:yyyyMMdd-HHmmss}.csv"));
        }
        catch (IOException ex) { _status.Text = ex.Message; }
    }

    // ---------- profile and MIDI input ----------

    private const string AnyDevice = "Any device";

    /// <summary>The game profiles next to the current one (e.g. 4-lane and 5-lane).</summary>
    private void FillProfiles()
    {
        _filling = true;
        _profiles.Items.Clear();
        foreach (var f in Directory.GetFiles(System.IO.Path.GetDirectoryName(_s.Profile.FilePath)!, "*.json").Order())
            _profiles.Items.Add(System.IO.Path.GetFileNameWithoutExtension(f));
        _profiles.SelectedItem = System.IO.Path.GetFileNameWithoutExtension(_s.Profile.FilePath);
        _filling = false;
    }

    private void SwitchProfile()
    {
        if (_filling || _profiles.SelectedItem is not string name) return;
        string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_s.Profile.FilePath)!, name + ".json");
        if (string.Equals(path, _s.Profile.FilePath, StringComparison.OrdinalIgnoreCase)) return;
        _next = path;
        Close(); // OnClosing may ask to save; Cancel there keeps this window and profile
    }

    /// <summary>Connected inputs; the kit's own name filter is listed too when no connected input matches it.</summary>
    private void FillDevices()
    {
        _filling = true;
        string? current = _s.Kit.Device;
        _devices.Items.Clear();
        _devices.Items.Add(AnyDevice);
        foreach (var d in MidiSource.ListDevices()) _devices.Items.Add(d);
        int index = current is null ? 0 : _devices.Items.Cast<string>().ToList().FindIndex(1, d => d.Contains(current, StringComparison.OrdinalIgnoreCase));
        if (index < 0) index = _devices.Items.Add(current!);
        _devices.SelectedIndex = index;
        _filling = false;
    }

    private void SetDevice()
    {
        if (_filling || _devices.SelectedItem is not string device) return;
        string? name = device == AnyDevice ? null : device;
        int? channel = _channels.SelectedIndex <= 0 ? null : _channels.SelectedIndex; // item N is "ch N"
        if (_devices.SelectedIndex > 0 && _s.Kit.Device is { } filter && device.Contains(filter, StringComparison.OrdinalIgnoreCase))
            name = filter; // same input as before: keep the kit's filter
        if (name == _s.Kit.Device && channel == _s.Kit.Channel) return;
        _s.SetDevice(name, channel);
        _dirty = true;
    }

    private bool Save()
    {
        try
        {
            _s.Kit.Save(_s.Profile.DrumsPath);
            _s.Profile.Save();
            _dirty = false;
            _status.Text = $"Saved {System.IO.Path.GetFileName(_s.Profile.DrumsPath)} and {System.IO.Path.GetFileName(_s.Profile.FilePath)}.";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status.Text = $"Save failed: {ex.Message}";
            return false;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_dirty)
        {
            var answer = MessageBox.Show(this, "Save changes to the drum kit and profile?", "MIDI Drum Mapper", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Cancel || (answer == MessageBoxResult.Yes && !Save()))
            {
                e.Cancel = true;
                _next = null; // a profile switch was cancelled too: show the current profile again
                FillProfiles();
                return;
            }
        }
        _s.UiAttached = false;
        base.OnClosing(e);
    }

    // ---------- live ----------

    private void Tick()
    {
        _s.Pump();
        while (_s.LogLines.TryDequeue(out var line)) { Console.WriteLine(line); _status.Text = line; }

        while (_s.UiEvents.TryDequeue(out var ev))
        {
            if (ev.Velocity == 0) continue; // releases: nothing to show
            string where = ev.Outcomes.Length == 0 ? "not mapped" : string.Join(", ", ev.Outcomes.Select(o => $"{Friendly(o.Action)}: {o.Result}"));
            _lastMidi.Text = $"Last MIDI: note {ev.Note} ({Velocity.NoteName(ev.Note)})  v{ev.Velocity}  →  {where}";
            if (_learn is not null) { Learn(ev.Note); continue; }
            foreach (var o in ev.Outcomes)
            {
                if (!_rows.TryGetValue((o.Action, ev.Note), out var row)) continue;
                row.Bar.Width = BarWidth * ev.Velocity / 127;
                row.FlashedAt = DateTime.UtcNow;
                bool hit = o.Result == HitResult.Hit;
                row.Dot.Fill = hit ? Good : Bad;
                row.Verdict.Foreground = hit ? Good : Bad;
                row.Verdict.Text = o.Result switch
                {
                    HitResult.Hit => "HIT",
                    HitResult.BelowVelocity => $"weak: {ev.Velocity} < {row.MinVelocity}",
                    HitResult.Debounced => "debounce",
                    HitResult.ActionGate => "lane gate (5 ms)",
                    HitResult.NoEdge => "no release since last hit",
                    _ => o.Result.ToString(),
                };
            }
        }

        var now = DateTime.UtcNow;
        foreach (var row in _rows.Values)
        {
            double fade = Math.Clamp((now - row.FlashedAt).TotalMilliseconds / 400, 0, 1);
            row.Dot.Opacity = 1 - 0.75 * fade;
            row.Bar.Opacity = 1 - 0.6 * fade;
        }

        bool on = _s.OutputEnabled;
        _output.Content = on ? "OUTPUT ON" : "OUTPUT OFF";
        _output.Background = on ? Good : Off;
        Title = $"MIDI Drum Mapper - {(on ? "OUTPUT ON" : "output off")}{(_dirty ? " *" : "")}";
        _device.Text = _s.Midi.IsOpen ? $"● {_s.Midi.DeviceName}  ·  ch {_s.Kit.Channel?.ToString() ?? "all"}" : "○ waiting for the MIDI device...";
        _device.Foreground = _s.Midi.IsOpen ? Good : Bad;
        _hold.Text = $"{_s.HoldMs} ms";
        _record.Content = _s.RecordingPath is null ? "● Record session" : "■ Stop recording";
        if ((now - _lastStats).TotalMilliseconds > 250) { _stats.Text = _s.Stats.ToString(); _lastStats = now; }
    }

    // ---------- helpers ----------

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex CamelSplit();

    /// <summary>FiveLaneRedDrum → 5-LANE RED DRUM.</summary>
    private static string Friendly(string action) =>
        CamelSplit().Replace(action, " ").Replace("Five Lane", "5-Lane").Replace("Four Lane", "4-Lane").ToUpperInvariant();

    private static Brush LaneColor(string action) =>
        action.Contains("Red") ? Hex("#E53935") : action.Contains("Yellow") ? Hex("#FDD835") : action.Contains("Blue") ? Hex("#1E88E5")
        : action.Contains("Orange") ? Hex("#FB8C00") : action.Contains("Green") ? Hex("#43A047") : action == "Kick" ? Hex("#8E24AA") : Dim;

    // Frozen: the static brushes are shared by windows on different threads (one window per profile).
    private static SolidColorBrush Hex(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static TextBlock T(string text, double size, Brush? color = null, bool bold = false) =>
        new() { Text = text, FontSize = size, Foreground = color ?? Fg, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };

    private static Button Btn(string text, RoutedEventHandler click, double width, Brush? bg = null)
    {
        var b = new Button { Content = text, MinWidth = width, Height = 30, Padding = new Thickness(8, 0, 8, 0), FontSize = 13, Foreground = Fg, Background = bg ?? Header, BorderBrush = Accent, Cursor = Cursors.Hand };
        b.Click += click;
        return b;
    }

    private static ComboBox Combo(double width) =>
        new() { Width = width, Height = 28, FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center };

    private static T2 Pad<T2>(T2 e, double left = 0, double top = 0, double right = 8, double bottom = 0) where T2 : FrameworkElement
    {
        e.Margin = new Thickness(left, top, right, bottom);
        return e;
    }
}
