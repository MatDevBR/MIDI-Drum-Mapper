using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MidiDrumMapper.Core;
using static MidiDrumMapper.Theme;

namespace MidiDrumMapper;

/// <summary>
/// YARG-style mapping screen: one row group per action, hit a pad to bind it, live value and verdict per note,
/// min velocity and debounce per note. Edits apply live; Save writes the drum kit and the game profile.
/// Code-only WPF (no XAML) on its own STA thread. Visual rules: docs/design/DESIGN_SYSTEM.md.
/// </summary>
sealed class MappingWindow : Window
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

    private const double BarWidth = 120, LiveWidth = 290, WideFrom = 1300, NarrowKitHeight = 210, WideKitHeight = 260;

    private sealed class NoteRow
    {
        public required Rectangle Bar;
        public required TextBlock Value, Verdict;
        public required int MinVelocity;
        public DateTime FlashedAt = DateTime.MinValue;
        public bool Idle = true;
    }

    private readonly Session _s;
    private readonly StackPanel _cards = new();
    private readonly TextBlock _device = T("", 12, Fg2), _hold = T("", 13), _unsaved = T("● Unsaved", 12, Warn),
        _lastMidi = new() { Text = "Last MIDI: —", FontFamily = Mono, FontSize = 12, Foreground = Fg2, TextTrimming = TextTrimming.CharacterEllipsis },
        _status = new() { FontFamily = Mono, FontSize = 12, Foreground = Fg2, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center },
        _stats = new() { FontFamily = Mono, FontSize = 12, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly Ellipse _conn = new() { Width = 8, Height = 8, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _output, _save;
    private readonly Border _liveStrip = new() { Height = 2, Background = OutputOn, Visibility = Visibility.Collapsed };
    private readonly DrumKitView _kit = new() { MaxHeight = NarrowKitHeight, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 8, 8) };
    private readonly DockPanel _kitPane = new();
    private readonly MonitorView _monitor;
    private readonly DiagnosticsView _diag;
    private readonly StackPanel _rec = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 0), Visibility = Visibility.Collapsed, ToolTip = "Recording a session (Diagnostics)" };
    private readonly Dictionary<(string Action, int Note), NoteRow> _rows = [];
    private readonly Dictionary<string, Border> _groups = [];
    private readonly List<TextBlock> _yarg = []; // YARG columns, shown in wide windows only
    private (string Action, int? Replace)? _learn;
    private bool _dirty;
    private DateTime _lastStats;
    // Status bar summary: real counters only (rejections are not summed: one note can reach two lanes).
    private readonly Run _sumCounts = new(), _sumFailures = new(), _sumLatency = new();
    private string? _next;
    private readonly ComboBox _profiles = Combo(160), _devices = Combo(180), _channels = Combo(72);
    private bool _filling; // true while combo items are rebuilt: ignore SelectionChanged
    // Last values shown: the 16 ms tick only touches the UI when one of these changes.
    private bool? _shownOn, _shownOpen, _shownDirty, _wide;
    private int _shownHold = -1;
    private int? _shownChannel;
    private string? _shownDevice, _shownLearn;

    private MappingWindow(Session s)
    {
        _s = s;
        _s.UiAttached = true;
        Title = "MIDI Drum Mapper";
        Width = 1040; Height = 880; MinWidth = 760;
        Resources = CreateResources();
        UseDarkTitleBar(this);
        Background = Bg;
        Foreground = Fg;
        FontFamily = Ui;
        FontSize = 13;

        _output = Btn("", (_, _) => _s.Toggle(), 132);
        _output.Height = 32;
        _output.FontWeight = FontWeights.SemiBold;
        _output.ToolTip = $"Send keys to the game. Shortcut: {Hotkey.Description}";
        _monitor = new MonitorView(_s.StartTicks);
        _diag = new DiagnosticsView(_s);
        _save = Btn("Save", (_, _) => Save(), 64);
        _save.ToolTip = "Save the drum kit and the profile";
        _hold.FontFamily = Mono;
        _hold.MinWidth = 50;
        _hold.TextAlignment = TextAlignment.Center;
        _unsaved.Margin = new Thickness(0, 0, 12, 0);
        _unsaved.Visibility = Visibility.Collapsed;
        _rec.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Rec, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
        _rec.Children.Add(T("REC", 11, Rec, bold: true));

        // ---------- transport bar: output and hold | profile | MIDI input ... status and Save ----------
        static StackPanel Group(params UIElement[] items)
        {
            var g = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 20, 4) };
            foreach (var item in items) g.Children.Add(item);
            return g;
        }
        static TextBlock Label(string text) => Pad(T(text, 12, Fg2), right: 8);
        Button Step(string text, int delta)
        {
            var b = Btn(text, (_, _) => { _s.SetHold(_s.HoldMs + delta); _dirty = true; }, 28, variant: "Ghost");
            b.Padding = new Thickness(0);
            b.ToolTip = delta < 0 ? "Hold 1 ms shorter" : "Hold 1 ms longer";
            AutomationProperties.SetName(b, delta < 0 ? "Hold shorter" : "Hold longer");
            return b;
        }

        FillProfiles();
        FillDevices();
        _channels.Items.Add("All");
        for (int ch = 1; ch <= 16; ch++) _channels.Items.Add($"ch {ch}");
        _channels.SelectedIndex = _s.Kit.Channel ?? 0;
        _profiles.SelectionChanged += (_, _) => SwitchProfile();
        _devices.DropDownOpened += (_, _) => FillDevices();
        _devices.SelectionChanged += (_, _) => SetDevice();
        _channels.SelectionChanged += (_, _) => SetDevice();
        _profiles.ToolTip = "Game profile (opens it in this window)";
        _devices.ToolTip = "MIDI input";
        _channels.ToolTip = "MIDI channel";
        AutomationProperties.SetName(_profiles, "Profile");
        AutomationProperties.SetName(_devices, "MIDI device");
        AutomationProperties.SetName(_channels, "MIDI channel");

        var groups = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        groups.Children.Add(Group(Pad(_output, right: 16), Label("Hold"), Step("−", -1), _hold, Step("+", +1)));
        groups.Children.Add(Group(Label("Profile"), _profiles, Pad(T(Friendly(_s.Profile.Group.ToString()), 12, Muted), left: 8, right: 0)));
        groups.Children.Add(Group(Label("MIDI"), Pad(_devices, right: 6), Pad(_channels, right: 12), _conn, _device));

        var state = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 0, 4) };
        if (_s.DryRun)
            state.Children.Add(new Border
            {
                BorderBrush = Warn, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center, ToolTip = "Dry run: keys are logged, never sent", Child = T("DRY RUN", 11, Warn, bold: true),
            });
        state.Children.Add(_rec);
        state.Children.Add(_unsaved);
        state.Children.Add(_save);
        // Grid, not DockPanel: Tab follows the visual order (Output ... MIDI, then Save).
        var transportGrid = new Grid { Children = { groups, state } };
        transportGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        transportGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(state, 1);

        var transport = new Border
        {
            Background = Surface1, BorderBrush = Divider, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(12, 4, 12, 4),
            Child = transportGrid,
        };

        // ---------- pages: tabs instead of a side menu ----------
        // Pages stay alive and are only hidden, so the monitor and the log keep filling in the background.
        DockPanel.SetDock(_lastMidi, Dock.Top);
        _lastMidi.Margin = new Thickness(12, 10, 12, 6);
        _kitPane.Children.Add(_lastMidi);
        _kitPane.Children.Add(_kit);
        var mapping = new DockPanel();
        DockPanel.SetDock(_kitPane, Dock.Top);
        mapping.Children.Add(_kitPane);
        mapping.Children.Add(new ScrollViewer { Content = _cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12, 4, 8, 8) });
        var pages = new Grid { Children = { mapping, _monitor, _diag } };

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 0) };
        // One Tab stop for the page tabs; arrow keys move between them, Space selects.
        KeyboardNavigation.SetTabNavigation(tabs, KeyboardNavigationMode.Once);
        KeyboardNavigation.SetDirectionalNavigation(tabs, KeyboardNavigationMode.Cycle);
        foreach (var (name, page) in new (string, FrameworkElement)[] { ("Mapping", mapping), ("Monitor", _monitor), ("Diagnostics", _diag) })
        {
            var tab = new RadioButton { Content = name };
            tab.SetResourceReference(StyleProperty, "Tab");
            tab.Checked += (_, _) => { foreach (FrameworkElement p in pages.Children) p.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed; };
            tabs.Children.Add(tab);
        }
        ((RadioButton)tabs.Children[0]).IsChecked = true;
        var tabBar = new Border { BorderBrush = Divider, BorderThickness = new Thickness(0, 0, 0, 1), Child = tabs };

        // ---------- status bar: last status or log line | counters ----------
        var statusGrid = new Grid { Height = 26 };
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _stats.Inlines.AddRange(new[] { _sumCounts, _sumFailures, _sumLatency });
        statusGrid.SizeChanged += (_, _) => _stats.MaxWidth = Math.Max(0, statusGrid.ActualWidth - 240); // the last message keeps at least 240 px
        Grid.SetColumn(_stats, 1);
        _stats.Margin = new Thickness(16, 0, 0, 0);
        statusGrid.Children.Add(_status);
        statusGrid.Children.Add(_stats);
        var statusBar = new Border { Background = Surface1, BorderBrush = Divider, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(12, 0, 12, 0), Child = statusGrid };

        var head = new StackPanel { Children = { _liveStrip, transport, tabBar } };
        var root = new DockPanel();
        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(statusBar, Dock.Bottom);
        root.Children.Add(head);
        root.Children.Add(statusBar);
        root.Children.Add(pages);
        Content = root;

        BuildCards();
        SizeChanged += (_, _) => Layout();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && _learn is not null) { _learn = null; _status.Text = "Learning cancelled."; } };
        new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Normal, (_, _) => Tick(), Dispatcher).Start();
    }

    /// <summary>
    /// Wide windows get a larger kit and one-line note rows. The kit stays above the list: its 880x260 drawing is too flat
    /// for a side column, which left most of that column empty. Runs on resize only, never in Tick.
    /// </summary>
    private void Layout()
    {
        bool wide = ActualWidth >= WideFrom;
        // Kit at most 30% of the window height, so short windows (or high display scaling) keep room for the lanes.
        _kit.MaxHeight = Math.Min(wide ? WideKitHeight : NarrowKitHeight, Math.Max(120, ActualHeight * 0.3));
        if (wide == _wide) return;
        _wide = wide;
        foreach (var y in _yarg) y.Visibility = wide ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------- lane groups ----------

    private void BuildCards()
    {
        _cards.Children.Clear();
        _rows.Clear();
        _groups.Clear();
        _yarg.Clear();
        _shownLearn = null;
        var order = _s.Profile.Keys.Keys.ToList();
        foreach (var a in _s.Actions.OrderBy(a => order.IndexOf(a.Name) is var i && i < 0 ? int.MaxValue : i))
            _cards.Children.Add(ActionCard(a));
        _kit.SetMapping(_s.Actions, _s.Profile.Keys);
    }

    private UIElement ActionCard(ActionBinding a)
    {
        var keyBox = new TextBox { Text = _s.Profile.Keys.GetValueOrDefault(a.Name, ""), Width = 84, Height = 24, FontFamily = Mono, ToolTip = "Keyboard key: A-Z, Space, Backspace, D0-D9, F1... Empty = no key." };
        AutomationProperties.SetName(keyBox, $"Key for {Friendly(a.Name)}");
        keyBox.LostFocus += (_, _) => SetKey(a.Name, keyBox);
        keyBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) SetKey(a.Name, keyBox); };

        var add = Btn("+ Add note", (_, _) => StartLearn(a.Name, null), 0, variant: "Ghost");
        add.Height = 24;
        add.ToolTip = "Then hit the pad to bind";
        var right = new StackPanel { Orientation = Orientation.Horizontal };
        right.Children.Add(Pad(T("Key", 12, Muted), right: 6));
        right.Children.Add(Pad(keyBox, right: 6));
        right.Children.Add(add);
        DockPanel.SetDock(right, Dock.Right);
        var header = new DockPanel { Margin = new Thickness(12, 6, 6, 4), Children = { right, T(Friendly(a.Name), 14, Fg, bold: true) } };

        var body = new StackPanel { Children = { header } };
        if (a.Controls.Count == 0) body.Children.Add(Pad(T("No note bound. Click \"+ Add note\" and hit a pad.", 12, Muted), left: 12, bottom: 8));
        foreach (var c in a.Controls) body.Children.Add(NoteRowUi(a, c));

        var strip = new Border { Width = 3, Background = LaneColor(a.Name), CornerRadius = new CornerRadius(3, 0, 0, 3) };
        DockPanel.SetDock(strip, Dock.Left);
        // The border stays transparent; it turns accent while this lane waits for a pad (learn).
        var group = new Border
        {
            Margin = new Thickness(0, 0, 0, 6), Background = Surface1, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Child = new DockPanel { Children = { strip, body } },
        };
        _groups[a.Name] = group;
        return group;
    }

    /// <summary>
    /// One note: [note] [meter value verdict] [Min velocity] [Debounce] ... [Re-learn Delete].
    /// Every column has a fixed width, so the columns line up across rows and lanes. Narrow windows move
    /// Min velocity and Debounce to a second line under the meter; the actions stay at the end of the first line.
    /// </summary>
    private UIElement NoteRowUi(ActionBinding a, ControlBinding c)
    {
        var id = new TextBlock { FontFamily = Mono, FontSize = 13, Width = 70, Margin = new Thickness(0, 5, 0, 0), VerticalAlignment = VerticalAlignment.Top, ToolTip = $"MIDI note {c.Note}" };
        id.Inlines.Add(new Run($"{c.Note:000}") { Foreground = Fg });
        id.Inlines.Add(new Run($" {Velocity.NoteName(c.Note)}") { Foreground = Fg2, FontSize = 12 });

        var relearn = Btn("Re-learn", (_, _) => StartLearn(a.Name, c.Note), 0, variant: "Ghost");
        var delete = Btn("Delete", (_, _) => RemoveNote(a.Name, c.Note), 0, variant: "Danger");
        relearn.Height = delete.Height = 24;
        relearn.FontSize = delete.FontSize = 12;
        relearn.ToolTip = "Replace this note: hit the new pad";
        delete.ToolTip = "Remove this note from the lane";
        AutomationProperties.SetName(relearn, $"Re-learn note {c.Note}"); // visible label first, then which row
        AutomationProperties.SetName(delete, $"Delete note {c.Note}");
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Height = 28, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 0, 0), Children = { relearn, delete } };
        Grid.SetColumn(actions, 2);

        // Live: velocity meter with the Min velocity mark, last value, verdict. Placeholders until the first strike.
        var meter = new Grid { Width = BarWidth, Height = 12, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent, ToolTip = "Last velocity. The mark is Min velocity." };
        var fill = new Rectangle { Height = 6, RadiusX = 3, RadiusY = 3, Fill = Muted, Width = 0, HorizontalAlignment = HorizontalAlignment.Left };
        var marker = new Rectangle { Fill = Accent, Width = 2, Height = 12, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(BarWidth * c.MinVelocity / 127, 0, 0, 0) };
        meter.Children.Add(new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Surface3 });
        meter.Children.Add(fill);
        meter.Children.Add(marker);
        var value = new TextBlock { Text = "—", FontFamily = Mono, FontSize = 12, Foreground = Muted, Width = 28, TextAlignment = TextAlignment.Right, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var verdict = T("no hit yet", 12, Muted);
        verdict.Width = 110;
        verdict.TextTrimming = TextTrimming.CharacterEllipsis;
        var live = new StackPanel { Orientation = Orientation.Horizontal, Height = 28, Width = LiveWidth, Children = { meter, value, verdict } };
        _rows[(a.Name, c.Note)] = new NoteRow { Bar = fill, Value = value, Verdict = verdict, MinVelocity = c.MinVelocity };

        // The YARG press point is a column in wide windows and a tooltip on the Min velocity column otherwise.
        string yarg = c.YargPressPoint is null ? $"YARG ≈ {c.MinVelocity / 127f:0.0000000}" : $"YARG {c.YargPressPoint}";
        var yargText = T(yarg, 12, Muted);
        yargText.Width = 104;
        yargText.TextTrimming = TextTrimming.CharacterEllipsis;
        yargText.Visibility = _wide == true ? Visibility.Visible : Visibility.Collapsed;
        _yarg.Add(yargText);
        StackPanel? minColumn = null;
        minColumn = SliderBox($"Min velocity, note {c.Note}", c.MinVelocity, 1, 127, yargText, v =>
        {
            marker.Margin = new Thickness(BarWidth * v / 127, 0, 0, 0);
            _rows[(a.Name, c.Note)].MinVelocity = v;
            yargText.Text = $"YARG ≈ {v / 127f:0.0000000}";
            minColumn!.ToolTip = yargText.Text;
            UpdateNote(a.Name, c.Note, x => x with { MinVelocity = v, YargPressPoint = null });
        });
        minColumn.Children.Insert(0, Label("Min velocity", 80));
        minColumn.Margin = new Thickness(0, 0, 16, 0);
        minColumn.ToolTip = yarg;
        var debounce = SliderBox($"Debounce ms, note {c.Note}", (int)c.DebounceMs, 0, 200, T("ms", 12, Muted),
            v => UpdateNote(a.Name, c.Note, x => x with { DebounceMs = v }));
        debounce.Children.Insert(0, Label("Debounce", 64));
        debounce.ToolTip = $"Debounce mode: {c.Mode}";

        // Min and Debounce wrap together, so they stay one block whatever the width.
        var parameters = new StackPanel { Orientation = Orientation.Horizontal, Children = { minColumn, debounce } };
        // Grid, not DockPanel: children in visual order, so Tab goes note, meter, sliders, then Re-learn and Delete.
        var wrap = new WrapPanel { Children = { live, parameters } };
        Grid.SetColumn(wrap, 1);
        var row = new Grid { Margin = new Thickness(12, 0, 6, 6), Children = { id, wrap, actions } };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        return row;

        static TextBlock Label(string text, double width) { var t = T(text, 12, Fg2); t.Width = width; return t; }
    }

    private static StackPanel SliderBox(string name, int value, int min, int max, UIElement extra, Action<int> changed)
    {
        var slider = new Slider { Minimum = min, Maximum = max, Value = value, Width = 96, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
        var box = new TextBox { Text = value.ToString(), Width = 40, Height = 24, FontFamily = Mono, FontSize = 12, TextAlignment = TextAlignment.Right, Margin = new Thickness(6, 0, 4, 0) };
        AutomationProperties.SetName(slider, name);
        AutomationProperties.SetName(box, name + " value");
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
        return new StackPanel { Orientation = Orientation.Horizontal, Height = 28, Children = { slider, box, extra } };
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
            box.ClearValue(BorderBrushProperty); // back to the theme border (red stays only while invalid)
            _dirty = true;
            _kit.SetMapping(_s.Actions, _s.Profile.Keys);
        }
        catch (InvalidDataException ex)
        {
            if (old is null) keys.Remove(action); else keys[action] = old;
            box.BorderBrush = Bad;
            _status.Text = ex.Message;
        }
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
        while (_s.LogLines.TryDequeue(out var line)) { Console.WriteLine(line); _status.Text = line; _status.ToolTip = line; _diag.AddLog(line); }

        while (_s.UiEvents.TryDequeue(out var ev))
        {
            _monitor.Add(ev);
            if (!ev.Msg.IsNote || ev.Velocity == 0) continue; // releases and CC: monitor only
            _kit.Show(ev);
            string where = ev.Outcomes.Length == 0 ? "not mapped" : string.Join(", ", ev.Outcomes.Select(o => $"{Friendly(o.Action)}: {o.Result}"));
            _lastMidi.Text = $"Last MIDI: note {ev.Note} ({Velocity.NoteName(ev.Note)})  v{ev.Velocity}  →  {where}";
            if (_learn is not null) { Learn(ev.Note); continue; }
            foreach (var o in ev.Outcomes)
            {
                if (!_rows.TryGetValue((o.Action, ev.Note), out var row)) continue;
                row.Bar.Width = BarWidth * ev.Velocity / 127;
                row.FlashedAt = DateTime.UtcNow;
                // Hit, too weak (velocity) or rejected by timing (debounce, lane gate, no release).
                Brush color = o.Result switch { HitResult.Hit => Good, HitResult.BelowVelocity => Bad, _ => Warn };
                row.Bar.Fill = color;
                row.Idle = false;
                row.Value.Text = Numbers[ev.Velocity & 127];
                row.Value.Foreground = Fg2;
                row.Verdict.FontWeight = FontWeights.SemiBold;
                row.Verdict.Foreground = color;
                row.Verdict.Text = o.Result switch
                {
                    HitResult.Hit => "HIT",
                    HitResult.BelowVelocity => $"weak: {ev.Velocity} < {row.MinVelocity}",
                    HitResult.Debounced => "debounce",
                    HitResult.ActionGate => "lane gate (5 ms)",
                    HitResult.NoEdge => "no release since last hit",
                    _ => o.Result.ToString(),
                };
                row.Verdict.ToolTip = row.Verdict.Text;
            }
        }

        var now = DateTime.UtcNow;
        foreach (var row in _rows.Values)
        {
            if (row.Idle) continue;
            double fade = Math.Clamp((now - row.FlashedAt).TotalMilliseconds / 400, 0, 1);
            row.Bar.Opacity = 1 - 0.5 * fade;
            row.Verdict.Opacity = 1 - 0.4 * fade;
            if (fade >= 1) { row.Idle = true; row.Bar.Fill = Muted; } // grey between strikes
        }
        _kit.Fade(now);

        // State below changes rarely: compare first, so the tick allocates nothing while nothing changes.
        bool on = _s.OutputEnabled;
        if (on != _shownOn || _dirty != _shownDirty)
        {
            if (on != _shownOn)
            {
                _output.Content = on ? "OUTPUT ON" : "OUTPUT OFF";
                _output.Background = on ? OutputOn : OutputOff;
                _output.Foreground = on ? OutputOnFg : OutputOffFg;
                _output.BorderBrush = on ? OutputOn : OutputOffLine;
                _liveStrip.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_dirty != _shownDirty)
            {
                _unsaved.Visibility = _dirty ? Visibility.Visible : Visibility.Collapsed;
                if (_dirty) _save.SetResourceReference(StyleProperty, "Primary"); else _save.ClearValue(StyleProperty);
            }
            Title = $"MIDI Drum Mapper - {(on ? "OUTPUT ON" : "output off")}{(_dirty ? " *" : "")}";
            _shownOn = on;
            _shownDirty = _dirty;
        }
        bool open = _s.Midi.IsOpen;
        if (open != _shownOpen || !ReferenceEquals(_s.Midi.DeviceName, _shownDevice) || _s.Kit.Channel != _shownChannel)
        {
            _device.Text = open ? "connected" : "waiting for device";
            _conn.Fill = open ? Good : Bad;
            _conn.ToolTip = _device.ToolTip = open ? $"{_s.Midi.DeviceName}  ·  ch {_s.Kit.Channel?.ToString() ?? "all"}" : "Waiting for the MIDI device...";
            _shownOpen = open;
            _shownDevice = _s.Midi.DeviceName;
            _shownChannel = _s.Kit.Channel;
        }
        if (_s.HoldMs != _shownHold) { _hold.Text = $"{_s.HoldMs} ms"; _shownHold = _s.HoldMs; }
        var learning = _learn?.Action;
        if (learning != _shownLearn)
        {
            if (_shownLearn is not null && _groups.TryGetValue(_shownLearn, out var was)) was.BorderBrush = Brushes.Transparent;
            if (learning is not null && _groups.TryGetValue(learning, out var now2)) now2.BorderBrush = Accent;
            _status.Foreground = learning is null ? Fg2 : Accent;
            _shownLearn = learning;
        }
        _rec.Visibility = _s.RecordingPath is null ? Visibility.Collapsed : Visibility.Visible;
        if ((now - _lastStats).TotalMilliseconds > 250)
        {
            var st = _s.Stats;
            long failures = Interlocked.Read(ref st.SendFailures);
            _sumCounts.Text = string.Create(CultureInfo.InvariantCulture, $"{Interlocked.Read(ref st.Received):N0} messages · {Interlocked.Read(ref st.Hits):N0} hits · ");
            _sumFailures.Text = string.Create(CultureInfo.InvariantCulture, $"{failures:N0} send failures");
            _sumFailures.Foreground = failures > 0 ? Bad : Muted;
            _sumLatency.Text = " · " + st.LatencyText();
            _stats.ToolTip = st.ToString();
            _diag.Refresh();
            _lastStats = now;
        }
    }

}
