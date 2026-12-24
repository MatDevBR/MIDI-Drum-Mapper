using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MidiDrumMapper.Core;
using static MidiDrumMapper.Theme;
using Path = System.Windows.Shapes.Path;

namespace MidiDrumMapper;

/// <summary>
/// Mapping screen, split end to end into physical input (left, neutral) and game output (right column, lane colours):
/// SIGNAL strip (last strike: note, pad, verdict | lane and key), kit drawing | game highway, then one group per lane of
/// the profile's layout: note rows (pad, note, last hit, min velocity, debounce) | lane, add-note and key.
/// Hit a pad to bind it; edits apply live; Save writes the drum kit and the game profile.
/// Code-only WPF (no XAML) on its own STA thread. Visual rules: docs/design/DESIGN_SYSTEM.md.
/// </summary>
sealed class MappingWindow : Window
{
    /// <summary>Returned by <see cref="Run"/> for "New drum kit…": the setup window runs once this session has let go of
    /// the MIDI input (Windows gives it to one program, and one window, at a time).</summary>
    public const string NewKit = "\0new drum kit";

    /// <summary>Shows the window until it closes. Returns the profile the user switched to, <see cref="NewKit"/>, or null.</summary>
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

    // Column widths shared by the table header and every row, so the columns line up. Hit, min velocity and debounce
    // wrap together under the meter in narrow windows (header and rows wrap at the same width).
    private const double BarWidth = 104, WideFrom = 1300, NarrowFrom = 1000, NarrowKitHeight = 210, WideKitHeight = 260,
        OutWide = 224, OutNarrow = 180, PadCol = 112, NoteCol = 72, HitCol = 222, MinCol = 132, YargCol = 104, DebCol = 148, ActCol = 120;

    private sealed class NoteRow
    {
        public required Rectangle Bar;
        public required TextBlock Value, Verdict;
        public required Border Root;
        public required int MinVelocity, Note, Lane;
        public required long DebounceMs;
        public DateTime FlashedAt = DateTime.MinValue;
        public bool Idle = true;
    }

    private readonly Session _s;
    private readonly StackPanel _cards = new();
    private readonly TextBlock _device = T("", 12, Fg2), _hold = T("", 13), _unsaved = T(Tr("● Unsaved"), 12, Warn),
        _signalIdle = new() { FontSize = 13, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center },
        _sigLane = new() { FontSize = 14, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center },
        _sigKey = new() { FontFamily = Mono, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center },
        _kitCaption = new() { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis },
        _outCaption = new() { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis },
        _pendingText = new() { FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Fg, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center },
        _status = new() { FontFamily = Mono, FontSize = 12, Foreground = Fg2, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center },
        _stats = new() { FontFamily = Mono, FontSize = 12, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _sigOut = new() { BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = Divider, Padding = new Thickness(10, 0, 8, 0) },
        _sigKeyCap = new() { BorderThickness = new Thickness(1), BorderBrush = DividerStrong, Background = Surface2, CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 0, 7, 0), Height = 24, MinWidth = 28, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center },
        _pendingBar = new() { Background = WarnBg, CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 5, 6, 5), Margin = new Thickness(12, 0, 12, 6) };
    private readonly Run _capShared = new() { Foreground = Muted }, _capGame = Caption(Tr("GAME"));
    // SIGNAL: plain TextBlocks side by side (Text only): inline Runs take the slow text path on every strike.
    // Main docked left, verdict fills the rest: a long verdict ends in "…" instead of being cut.
    private readonly DockPanel _signal = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock
        _sMain = new() { FontSize = 13, Foreground = Fg2 },
        _sVerdict = new() { FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    // "042 F#2" for every note: no string built per strike.
    private static readonly string[] NoteText = Enumerable.Range(0, 128).Select(n => $"{n:000} {Velocity.NoteName(n)}").ToArray();

    /// <summary>Reports no width to its parent, so text changing inside never re-measures the page. One line high.</summary>
    private sealed class SizeFence : Decorator
    {
        protected override Size MeasureOverride(Size available)
        {
            Child?.Measure(available);
            return new Size(0, Child?.DesiredSize.Height ?? 0);
        }
    }
    private readonly Ellipse _conn = new() { Width = 8, Height = 8, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _output, _save, _acceptAll, _update;
    private readonly Action _focusTab;
    private UpdateState? _shownUpdate;
    private Button? _profileMenu;
    private readonly Border _liveStrip = new() { Height = 2, Background = OutputOn, Visibility = Visibility.Collapsed };
    private readonly DrumKitView _kit = new() { MaxHeight = NarrowKitHeight, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 8, 8) };
    private readonly GameOutputView _out = new() { MaxHeight = NarrowKitHeight, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 0, 8) };
    private readonly MonitorView _monitor;
    private readonly DiagnosticsView _diag;
    private readonly StackPanel _rec = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 0), Visibility = Visibility.Collapsed, ToolTip = Tr("Recording a session (Diagnostics)") };
    private readonly Dictionary<(string Action, int Note), NoteRow> _rows = [];
    private readonly Dictionary<(string Action, int Note), (int Velocity, HitResult Result)> _lastHit = []; // outlives the rows: an edit rebuilds them
    private readonly Dictionary<int, Border> _groups = [], _cells = [];
    private readonly Dictionary<int, (Ellipse Dot, TextBox Key, TextBlock Mark)> _laneUi = [];
    private readonly Dictionary<string, int> _laneOf = [];
    private readonly List<FrameworkElement> _outCols = [], _minCols = [];
    private readonly List<TextBlock> _yarg = []; // YARG press point, shown in wide windows only
    private readonly List<(string Name, DrumGroup Group)> _kitUsers;
    private readonly List<(DockPanel Name, StackPanel Controls, StackPanel? Glyphs)> _laneCells = [];
    private Layout? _layout;
    private IReadOnlyList<Lane> _lanes = [];
    private IReadOnlyList<PendingLane> _pending = [];
    private IReadOnlyList<Suggestion> _sugg = [];
    private Dictionary<int, (string Lane, bool FromKit)> _suggestedLane = [];
    private (string Action, int? Replace)? _learn;
    private string? _sel; // "p<pad>" or "l<lane>": what was clicked last, for toggling
    private IReadOnlySet<int> _selLanes = new HashSet<int>(); // re-applied when the highway is rebuilt
    private bool _dirty, _dropped; // _dropped: "No" to saving; the edits are still on the screen until the window closes
    private DateTime _lastStats;
    // Status bar summary: real counters only (rejections are not summed: one note can reach two lanes).
    private readonly Run _sumCounts = new(), _sumFailures = new(), _sumLatency = new();
    private string? _next;
    private readonly ComboBox _profiles = Combo(170) /* "Guitar Hero — 5 Lanes" */, _devices = Combo(180), _channels = Combo(72);
    private bool _filling; // true while combo items are rebuilt: ignore SelectionChanged
    // Last values shown: the 16 ms tick only touches the UI when one of these changes.
    private bool? _shownOn, _shownOpen, _shownDirty, _wide, _narrow;
    private int _shownHold = -1;
    private int? _shownChannel;
    private string? _shownDevice;
    private int? _shownLearn;

    // ---- pads: zones (confirmed, or General MIDI suggestions), the pad bar, unassigned notes ----
    private IReadOnlyList<KitPad> _zones = [];
    private readonly int[] _padOfNote = new int[128];
    private readonly string[] _padText = new string[128], _sigPad = new string[128]; // "Snare", "Snare?" (suggestion) or "no pad"; SIGNAL: "pad Snare" or "no pad". No string per strike
    private int? _barPad, _zoneLearn; // pad in the pad bar; pad waiting for a strike (+ Zone)
    private readonly Grid _signalBand, _padBand;
    private readonly Border _padIn = new() { BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent, CornerRadius = new CornerRadius(4), Padding = new Thickness(9, 0, 8, 0) },
        _padOut = new() { BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = Divider, Padding = new Thickness(10, 0, 8, 0) };
    private readonly TextBlock _padName = new() { FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Accent, MaxWidth = 150, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) },
        _padFeeds = new() { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _padButtons = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly ChipRow _padChips, _unChips;
    private readonly Grid _capRow = new() { Height = 24, Margin = new Thickness(10, 0, 0, 2) };
    private readonly StackPanel _unRow = new() { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
    private readonly List<int> _unassigned = []; // notes no pad sends, in the order first hit
    private readonly Dictionary<int, int> _unHits = [];
    private readonly Dictionary<int, TextBlock> _unCount = [];

    // ---- setup step 3 (a profile the setup created, until Save & Finish): progress strip and a mark per lane ----
    private HashSet<(string Action, int Note)>? _tested; // hits heard as (action, note); null: no setup for this profile
    private bool _setupShown; // Finish later hides the strip in this window only
    private bool _setupReady;
    private Button _finish = null!;
    private readonly Border _setupBar = new() { Background = Surface1, CornerRadius = new CornerRadius(4), Padding = new Thickness(14, 8, 10, 8), Margin = new Thickness(12, 8, 12, 0) };
    private readonly TextBlock _setupTitle = T("", 14, bold: true),
        _setupProgress = new() { FontSize = 13, Foreground = Fg },
        _setupHelp = new() { FontSize = 12, Foreground = Fg2, TextWrapping = TextWrapping.Wrap };

    /// <summary>
    /// Chips on one line: the ones that fit, then "+N", whose menu reaches every hidden one. Fit runs on resize and when
    /// chips are rebuilt, never per strike.
    /// </summary>
    private sealed class ChipRow
    {
        private readonly StackPanel _panel = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _more;
        private readonly Action<UIElement, IEnumerable<object>> _openMenu;
        private readonly List<(FrameworkElement Chip, string Label, Action<UIElement>? Open)> _chips = [];
        public readonly Border Host = new() { ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center };

        public ChipRow(Action<UIElement, IEnumerable<object>> openMenu)
        {
            _openMenu = openMenu;
            _more = Btn("", (_, _) => OpenHidden(), 0, variant: "Ghost");
            _more.Height = 22;
            _more.FontSize = 12;
            _more.Padding = new Thickness(6, 0, 6, 0);
            _more.Visibility = Visibility.Collapsed;
            Host.Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _panel, _more } };
        }

        public void Clear() { _chips.Clear(); _panel.Children.Clear(); }

        /// <summary>"+N": a menu of the hidden chips; each opens that chip's own menu at "+N".</summary>
        private void OpenHidden() => _openMenu(_more, _chips.Where(c => c.Chip.Visibility != Visibility.Visible && c.Open is not null)
            .Select(c => (object)Item(c.Label, () => _more.Dispatcher.BeginInvoke(() => c.Open!(_more), DispatcherPriority.Input))));

        /// <summary>open: shows the chip's menu at the element given (the chip, or "+N" when the chip is hidden).</summary>
        public void Add(FrameworkElement chip, string label, Action<UIElement>? open)
        {
            _chips.Add((chip, label, open));
            _panel.Children.Add(chip);
        }

        public void Fit(double room)
        {
            if (room <= 0) return;
            foreach (var c in _chips) { c.Chip.Visibility = Visibility.Visible; c.Chip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); }
            if (_chips.Sum(c => c.Chip.DesiredSize.Width) > room) room -= 44; // room for "+N"
            double used = 0;
            int shown = 0;
            foreach (var c in _chips)
            {
                bool fits = shown == _chips.IndexOf(c) && used + c.Chip.DesiredSize.Width <= room;
                c.Chip.Visibility = fits ? Visibility.Visible : Visibility.Collapsed;
                if (fits) { used += c.Chip.DesiredSize.Width; shown++; }
            }
            int hidden = _chips.Count - shown;
            _more.Visibility = hidden > 0 ? Visibility.Visible : Visibility.Collapsed;
            _more.Content = $"+{hidden}";
            _more.ToolTip = Tf($"{hidden} more: {string.Join(", ", _chips.Skip(shown).Select(c => c.Label))}");
            AutomationProperties.SetName(_more, Tf($"{hidden} more"));
        }
    }

    private MappingWindow(Session s)
    {
        _s = s;
        _s.UiAttached = true;
        Title = "MIDI Drum Mapper";
        Width = 1100; Height = 880; MinWidth = 760;
        Resources = CreateResources();
        UseDarkTitleBar(this);
        Background = Bg;
        Foreground = Fg;
        FontFamily = Ui;
        FontSize = 13;

        _output = Btn("", (_, _) => _s.Toggle(), 132);
        _output.Height = 32;
        _output.FontWeight = FontWeights.SemiBold;
        _output.ToolTip = _s.DryRun ? Tf($"Dry run: keys are logged, never sent to the game. Shortcut: {Hotkey.Description}") : Tf($"Send keys to the game. Shortcut: {Hotkey.Description}");
        _layout = Layouts.Infer(_s.Profile) is { } id ? Layouts.Get(id) : null;
        string groupName = _layout?.Name ?? Friendly(_s.Profile.Group.ToString());
        _monitor = new MonitorView(_s.StartTicks, _layout?.Lanes.FirstOrDefault(l => l.Optional)?.Name ?? "");
        _diag = new DiagnosticsView(_s);
        _save = Btn(Tr("Save"), (_, _) => Save(), 64);
        _save.ToolTip = Tr("Save the drum kit and the profile");
        _acceptAll = Btn("", (_, _) => Accept(_sugg), 0);
        _acceptAll.Height = 26;
        _acceptAll.ToolTip = Tr("Bind the notes suggested for every empty lane. Hit each pad to check them.");
        _hold.FontFamily = Mono;
        _hold.MinWidth = 50;
        _hold.TextAlignment = TextAlignment.Center;
        _unsaved.Margin = new Thickness(0, 0, 12, 0);
        _unsaved.Visibility = Visibility.Collapsed;
        _rec.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Rec, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
        _rec.Children.Add(T("REC", 11, Rec, bold: true));
        _kitUsers = KitUsers();

        // ---------- transport bar: output and hold | profile | MIDI input ... status and Save ----------
        static StackPanel Group(params UIElement[] items)
        {
            var g = new StackPanel { Orientation = Orientation.Horizontal, MinHeight = 36, Margin = new Thickness(0, 0, 24, 0) };
            foreach (var item in items) g.Children.Add(item);
            return g;
        }
        static TextBlock Label(string text) => Pad(T(text, 12, Fg2), right: 8);
        Button Step(string text, int delta)
        {
            var b = Btn(text, (_, _) => { _s.SetHold(_s.HoldMs + delta); _dirty = true; }, 28, variant: "Ghost");
            b.Padding = new Thickness(0);
            b.ToolTip = delta < 0 ? Tr("Hold 1 ms shorter") : Tr("Hold 1 ms longer");
            AutomationProperties.SetName(b, delta < 0 ? Tr("Hold shorter") : Tr("Hold longer"));
            return b;
        }

        FillProfiles();
        FillDevices();
        _channels.Items.Add(Tr("All"));
        for (int ch = 1; ch <= 16; ch++) _channels.Items.Add(Tf($"ch {ch}"));
        _channels.SelectedIndex = _s.Kit.Channel ?? 0;
        _profiles.SelectionChanged += (_, _) => SwitchProfile();
        _devices.DropDownOpened += (_, _) => FillDevices();
        _devices.SelectionChanged += (_, _) => SetDevice();
        _channels.SelectionChanged += (_, _) => SetDevice();
        _profiles.ToolTip = Tr("Game profile (opens it in this window)");
        _devices.ToolTip = Tr("MIDI input");
        _channels.ToolTip = Help.Tip(Help.Channel);
        AutomationProperties.SetName(_profiles, Tr("Profile"));
        AutomationProperties.SetName(_devices, Tr("MIDI device"));
        AutomationProperties.SetName(_channels, Tr("MIDI channel"));
        // The input and channel belong to the kit: while one is being changed, say who else gets it.
        foreach (var box in new[] { _devices, _channels }) box.IsKeyboardFocusWithinChanged += (_, e) => ShowEditing((bool)e.NewValue ? true : null);

        var menu = new ContextMenu { Resources = Resources };
        foreach (var (text, action) in new (string, Action)[] { (Tr("New profile…"), NewProfile), (Tr("New drum kit…"), NewDrumKit), (Tr("Duplicate…"), Duplicate), (Tr("Rename…"), Rename), (Tr("Open…"), OpenProfile) })
        {
            var item = new MenuItem { Header = text };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        // Both names, always: whoever opened the app in the wrong language must find it.
        menu.Items.Add(Item("Language / Idioma", () => Then(_profileMenu!, LanguageItems)));
        menu.Items.Add(Item(Tr("Updates…"), () => Dispatcher.BeginInvoke(OpenUpdates, DispatcherPriority.Input)));
        var menuButton = _profileMenu = Btn("⋯", (_, _) => { }, 28, variant: "Ghost");
        menuButton.Padding = new Thickness(0);
        menuButton.ToolTip = Tr("Profile: new profile or drum kit, duplicate, rename, open. Language, updates");
        AutomationProperties.SetName(menuButton, Tr("Profile menu"));
        menuButton.Click += (_, _) => { menu.PlacementTarget = menuButton; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; menu.IsOpen = true; };

        // OUTPUT anchors the left over both rows; the groups wrap beside it, so Hold and MIDI share a left edge.
        var groups = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        groups.Children.Add(Group(Pad(Label("Hold"), right: 0), Pad(Help.Icon(Tr("hold"), Help.Hold), left: 2, right: 2), Step("−", -1), _hold, Step("+", +1)));
        groups.Children.Add(Group(Label(Tr("Profile")), _profiles, Pad(menuButton, left: 2, right: 0)));
        groups.Children.Add(Group(Label("MIDI"), Pad(_devices, right: 6), Pad(_channels, right: 12), _conn, _device));
        _output.VerticalAlignment = VerticalAlignment.Center;
        _output.Margin = new Thickness(0, 0, 16, 0);

        var state = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 0, 4) };
        if (_s.DryRun)
            state.Children.Add(new Border
            {
                BorderBrush = Warn, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center, ToolTip = Tr("Dry run: keys are logged, never sent"), Child = T(Tr("DRY RUN"), 11, Warn, bold: true),
            });
        state.Children.Add(_rec);
        state.Children.Add(_unsaved);
        state.Children.Add(_save);
        // Grid, not DockPanel: Tab follows the visual order (Output ... MIDI, then Save).
        var transportGrid = new Grid { Children = { _output, groups, state } };
        transportGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        transportGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        transportGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(groups, 1);
        Grid.SetColumn(state, 2);

        var transport = new Border
        {
            Background = Surface1, BorderBrush = Divider, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(12, 4, 12, 4),
            Child = transportGrid,
        };

        // ---------- Mapping page: SIGNAL | kit and game output | notices | header | lanes ----------
        _sigKeyCap.Child = _sigKey;
        var sigRight = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_sigKeyCap, Dock.Right);
        sigRight.Children.Add(_sigKeyCap);
        sigRight.Children.Add(_sigLane);
        _sigOut.Child = sigRight;
        _sigKeyCap.Visibility = Visibility.Collapsed;
        // Only the text of _sMain and _sVerdict changes per strike; the strip never resizes the page (SizeFence).
        _signal.Children.Add(DockLeft(_sMain));
        _signal.Children.Add(_sVerdict);
        _signal.Visibility = Visibility.Collapsed;
        _signalIdle.Text = Tr("No hits yet. Hit a pad.");
        var sigCaption = new TextBlock { Text = Tr("SIGNAL"), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Muted, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        var sigLeft = new DockPanel { Children = { DockLeft(sigCaption), new Grid { Children = { _signalIdle, _signal } } } };
        _signalBand = Split(new SizeFence { Child = new Border { Padding = new Thickness(10, 0, 10, 0), ClipToBounds = true, Child = sigLeft } }, _sigOut);
        _signalBand.Background = Surface1;

        // Pad bar: in the SIGNAL strip's place while a pad is selected (same 40 px, same columns), so nothing below moves.
        _padChips = new ChipRow(OpenMenu);
        _padChips.Host.SizeChanged += (_, e) => { if (e.WidthChanged) _padChips.Fit(_padChips.Host.ActualWidth); };
        var padCaption = new TextBlock { Text = "PAD", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Muted, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        _padIn.Child = new DockPanel { Children = { DockLeft(padCaption), DockLeft(_padName), DockRight(Pad(_padButtons, left: 8, right: 0)), _padChips.Host } };
        _padOut.Child = _padFeeds;
        _padBand = Split(new SizeFence { Child = _padIn }, _padOut);
        _padBand.Background = Surface1;
        _padBand.Visibility = Visibility.Collapsed;
        var signal = new Grid { Height = 40, Margin = new Thickness(12, 8, 12, 6), Children = { _signalBand, _padBand } };

        _kitCaption.Inlines.Add(Caption(Tr("KIT INPUT")));
        _kitCaption.Inlines.Add(new Run(System.IO.Path.GetFileNameWithoutExtension(_s.Profile.DrumsPath)) { Foreground = Fg, FontWeight = FontWeights.SemiBold });
        _kitCaption.Inlines.Add(_capShared);
        _kitCaption.ToolTip = Tf($"Drum kit '{_s.Kit.Name}' ({_s.Profile.DrumsPath}).\nShared by every profile on this kit: MIDI input, channel, pads and kick.\nShared by the profiles with the same lanes: each lane's notes, min velocity and debounce.\nKeys and Hold belong to each profile.");
        ShowEditing(null);
        _outCaption.Inlines.Add(_capGame);
        _outCaption.Inlines.Add(new Run(groupName) { Foreground = Fg, FontWeight = FontWeights.SemiBold }); // the layout's only label on this page
        // Caption row, fixed 24 px: UNASSIGNED chips sit at its right, so a new one never moves the page.
        _unChips = new ChipRow(OpenMenu);
        _unRow.Children.Add(new TextBlock
        {
            Text = Tr("NO PAD"), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Muted, Margin = new Thickness(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
            ToolTip = Tr("Notes hit this session that no pad on the drawing sends. A dot means it already feeds that lane. Click one to add it to a pad, make a pad of it or link it to a lane."),
        });
        _unRow.Children.Add(_unChips.Host);
        _kitCaption.VerticalAlignment = VerticalAlignment.Center;
        _capRow.Children.Add(_kitCaption);
        _capRow.Children.Add(_unRow);
        _capRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _capRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_unRow, 1);
        _capRow.SizeChanged += (_, e) => { if (e.WidthChanged) FitUnassigned(); };
        var kitPane = new DockPanel { Children = { DockTop(_capRow), _kit } };
        var outPane = new DockPanel { Children = { DockTop(Pad(_outCaption, left: 10, top: 4, bottom: 2)), _out } };
        var zone = Split(kitPane, new Border { Background = Surface1, CornerRadius = new CornerRadius(6), Padding = new Thickness(0, 0, 0, 6), Child = outPane });
        zone.Margin = new Thickness(12, 0, 12, 6);

        _pendingBar.Child = new DockPanel
        {
            Children =
            {
                DockRight(Pad(_acceptAll, left: 10, right: 0)),
                DockLeft(new Ellipse { Width = 7, Height = 7, Fill = Warn, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }),
                _pendingText,
            },
        };

        // Setup step 3: shown while the profile the setup created is unfinished (settings.json), until Save & Finish.
        var finishLater = Btn(Tr("Finish later"), (_, _) => { _setupShown = false; RefreshSetup(); }, 0, variant: "Ghost");
        finishLater.ToolTip = Tr("Hide this strip. It comes back the next time this profile opens.");
        var finish = _finish = Btn(Tr("Save & Finish"), (_, _) => FinishSetup(), 0);
        finish.ToolTip = Tr("Save the drum kit and the profile and end the setup");
        _setupBar.Child = new DockPanel
        {
            Children =
            {
                DockLeft(new StackPanel { Width = 150, VerticalAlignment = VerticalAlignment.Center, Children = { T(Tr("SETUP · STEP 3 OF 3"), 11, Muted, bold: true), _setupTitle } }),
                DockRight(new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { Pad(finishLater, right: 6), finish } }),
                new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0), Children = { _setupProgress, _setupHelp } },
            },
        };
        _setupBar.Visibility = Visibility.Collapsed;
        if (AppSettings.Setup(_s.Profile.FilePath) is { } setup)
        {
            _tested = [];
            foreach (var hit in setup.Tested)
                if (hit.LastIndexOf(':') is var i and > 0 && int.TryParse(hit[(i + 1)..], out int note)) _tested.Add((hit[..i], note));
            _setupShown = true;
        }

        var mapping = new DockPanel();
        foreach (var top in new FrameworkElement[] { _setupBar, signal, zone, _pendingBar, Header() }) mapping.Children.Add(DockTop(top));
        mapping.Children.Add(new ScrollViewer { Content = _cards, VerticalScrollBarVisibility = ScrollBarVisibility.Visible, Padding = new Thickness(12, 0, 8, 8) });
        _kit.PadClicked += SelectPad;
        _out.LaneClicked += SelectLane;
        // Kit edits (notes, filters, Accept) show who else they reach; the key belongs to the profile only.
        _cards.PreviewGotKeyboardFocus += (_, e) => ShowEditing(e.NewFocus is TextBox { Tag: "key" } or not Visual ? null
            : _groups.FirstOrDefault(g => g.Value.IsAncestorOf((Visual)e.NewFocus)) is { Value: not null } g ? WholeKit(_lanes[g.Key].Actions) : null);
        _cards.IsKeyboardFocusWithinChanged += (_, e) => { if (!(bool)e.NewValue) ShowEditing(null); };
        var pages = new Grid { Children = { mapping, _monitor, _diag } };

        var layoutTag = new TextBlock
        {
            Text = groupName.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Muted, Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center, ToolTip = Tf($"Active layout: {groupName}"),
        };
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 0) };
        // One Tab stop for the page tabs; arrow keys move between them, Space selects.
        KeyboardNavigation.SetTabNavigation(tabs, KeyboardNavigationMode.Once);
        KeyboardNavigation.SetDirectionalNavigation(tabs, KeyboardNavigationMode.Cycle);
        foreach (var (name, page) in new (string, FrameworkElement)[] { (Tr("Mapping"), mapping), (Tr("Monitor"), _monitor), (Tr("Diagnostics"), _diag) })
        {
            var tab = new RadioButton { Content = name };
            tab.SetResourceReference(StyleProperty, "Tab");
            tab.Checked += (_, _) =>
            {
                foreach (FrameworkElement p in pages.Children) p.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;
                layoutTag.Visibility = page == mapping ? Visibility.Collapsed : Visibility.Visible; // Mapping names it over the highway
            };
            tabs.Children.Add(tab);
        }
        ((RadioButton)tabs.Children[0]).IsChecked = true;
        // Back to the page tab, not the button: with the output on, the next kick (Space) would open the window again.
        _focusTab = () => tabs.Children.OfType<RadioButton>().First(t => t.IsChecked == true).Focus();
        var support = SupportWindow.Entry(() => { new SupportWindow(this).ShowDialog(); _focusTab(); });
        _update = Btn("", (_, _) => OpenUpdates(), 0, variant: "Ghost");
        _update.Foreground = Fg; // one tone above Support Project; it comes and goes, nothing else marks it
        _update.Visibility = Visibility.Collapsed;
        var entries = new StackPanel { Orientation = Orientation.Horizontal, Children = { _update, support } };
        // Tab follows the visual order from the tabs to Support Project. The layout tag is cut first when room is short.
        var tabBar = new Border { BorderBrush = Divider, BorderThickness = new Thickness(0, 0, 0, 1), Child = new DockPanel { LastChildFill = false, Children = { DockLeft(tabs), DockRight(entries), DockRight(layoutTag) } } };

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
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            if (_learn is not null || _zoneLearn is not null) { _learn = null; StopZone(); _s.Learning = false; _status.Text = Tr("Learning cancelled."); }
            else if (_sel is not null) Select(null, [], [], _ => false);
        };
        new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Normal, (_, _) => Tick(), Dispatcher).Start();
    }

    private static Run Caption(string text) => new(text + "   ") { FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Muted };
    private static T2 DockTop<T2>(T2 e) where T2 : UIElement { DockPanel.SetDock(e, Dock.Top); return e; }
    private static T2 DockLeft<T2>(T2 e) where T2 : UIElement { DockPanel.SetDock(e, Dock.Left); return e; }
    private static T2 DockRight<T2>(T2 e) where T2 : UIElement { DockPanel.SetDock(e, Dock.Right); return e; }

    /// <summary>Input (fluid) | output (the lane column): the split every band of the page shares.</summary>
    private Grid Split(UIElement input, FrameworkElement output)
    {
        var g = new Grid { Children = { input, output } };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(output, 1);
        output.Width = OutWidth;
        _outCols.Add(output);
        return g;
    }

    private double OutWidth => _narrow == true ? OutNarrow : OutWide;

    /// <summary>Input columns of a row or of the header: pad, note, [hit, min, debounce] (wrapping), actions.</summary>
    private static Grid Columns(UIElement pad, UIElement note, WrapPanel live, UIElement actions)
    {
        var g = new Grid { Children = { pad, note, live, actions } };
        foreach (var w in new[] { new GridLength(PadCol), new GridLength(NoteCol), new GridLength(1, GridUnitType.Star), new GridLength(ActCol) })
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        Grid.SetColumn(note, 1);
        Grid.SetColumn(live, 2);
        Grid.SetColumn(actions, 3);
        return g;
    }

    private Grid Header()
    {
        TextBlock H(string text, double width = double.NaN) => new() { Text = text, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Muted, Width = width };
        static StackPanel Helped(TextBlock h, Button help, double width) => new() { Orientation = Orientation.Horizontal, Width = width, Children = { h, help } };
        var min = Helped(H(Tr("MIN VELOCITY")), Help.Icon(Tr("min velocity"), Help.MinVelocity, PlacementMode.Top), MinCol);
        _minCols.Add(min);
        var cols = Columns(H("PAD"), H(Tr("NOTE")), new WrapPanel { Children = { H(Tr("LAST HIT"), HitCol), min, Helped(H("DEBOUNCE"), Help.Icon(Tr("debounce"), Help.Debounce, PlacementMode.Top), DebCol) } }, new Border());
        cols.Margin = new Thickness(11, 0, 0, 0); // group border 1 + row bar 2 + row padding 8
        var lane = H(Tr("LANE · KEY"));
        var g = Split(cols, new Border { Padding = new Thickness(14, 0, 0, 0), Child = lane }); // lane strip 3 + cell padding 10 + frame 1
        g.Margin = new Thickness(12, 0, 19, 4); // + scroll bar 10, list padding 8, group border 1
        return g;
    }

    /// <summary>
    /// Wide windows: larger kit and the YARG press point column. Narrow windows: a slimmer lane column.
    /// Runs on resize only, never in Tick.
    /// </summary>
    private void Layout()
    {
        bool wide = ActualWidth >= WideFrom, narrow = ActualWidth < NarrowFrom;
        FitKitHeight();
        // Narrow windows: the dot alone says connected (its tooltip names the input), so the MIDI group keeps its row.
        _device.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        if (narrow != _narrow) { _narrow = narrow; _capGame.Text = narrow ? "" : Tr("GAME   "); foreach (var c in _outCols) c.Width = OutWidth; RefreshPending(); } // the highway is drawn at the column width
        if (wide == _wide) return;
        _wide = wide;
        foreach (var y in _yarg) y.Visibility = wide ? Visibility.Visible : Visibility.Collapsed;
        foreach (var m in _minCols) m.Width = wide ? MinCol + YargCol : MinCol;
    }

    /// <summary>Kit and highway at most 30% of the window height, so short windows (or high display scaling) keep room
    /// for the lanes. The extra pads' row adds to the kit's height instead of shrinking the kit.</summary>
    private void FitKitHeight()
    {
        double max = Math.Min(ActualWidth >= WideFrom ? WideKitHeight : NarrowKitHeight, Math.Max(120, ActualHeight * 0.3));
        _out.MaxHeight = max;
        _kit.MaxHeight = max * _kit.HeightScale;
    }

    // ---------- lane groups ----------

    private void BuildCards()
    {
        _cards.Children.Clear();
        _rows.Clear();
        _groups.Clear();
        _cells.Clear();
        _laneUi.Clear();
        _laneCells.Clear();
        _laneOf.Clear();
        _outCols.RemoveAll(c => c.Tag is "lane");
        _minCols.RemoveRange(1, _minCols.Count - 1); // keep the header's
        _yarg.Clear();
        _shownLearn = null;
        _sel = null;
        _selLanes = new HashSet<int>();
        _kit.Select([]);

        // Which pad each note finds (confirmed zone, else a General MIDI suggestion), once per rebuild: strikes only read it.
        // Default names are translated on screen only: the kit file keeps the English ones.
        _zones = _s.Kit.Zones().Select(p => p.Piece == PadPiece.Extra ? p : p with { Name = Tr(p.Name) }).ToList();
        Array.Fill(_padOfNote, -1);
        for (int i = 0; i < _zones.Count; i++) foreach (int n in _zones[i].Notes) _padOfNote[n] = i;
        for (int n = 0; n < 128; n++)
            _padText[n] = _padOfNote[n] is var p and >= 0 ? _zones[p].Name : Tr("no pad"); // a General MIDI guess differs only in grey (PadCell): a "?" on every row of a working profile read as doubt
        for (int n = 0; n < 128; n++) _sigPad[n] = _padOfNote[n] < 0 ? Tr("no pad") : "pad " + _padText[n];

        var actions = _s.Actions;
        // Elite has no layout: one lane per action, as before.
        _lanes = _layout?.Lanes ?? actions.Select(a => new Lane(Friendly(a.Name), false, [a.Name])).ToList();
        for (int i = 0; i < _lanes.Count; i++) foreach (var a in _lanes[i].Actions) _laneOf[a] = i;
        _sugg = _layout is null ? [] : Layouts.Suggest(_s.Kit, _layout.Id);
        _suggestedLane = _sugg.GroupBy(x => x.Note).ToDictionary(g => g.Key, g => (_lanes[_laneOf[g.First().Action]].Name, g.First().FromKit));
        for (int i = 0; i < _lanes.Count; i++) _cards.Children.Add(LaneGroup(i, actions));

        var mapped = actions.Where(a => _laneOf.ContainsKey(a.Name)).SelectMany(a => a.Controls).Select(c => c.Note).ToHashSet();
        var kitNotes = _s.Kit.Actions.SelectMany(a => a.Controls).Select(c => c.Note).ToHashSet();
        _kit.SetMapping(_zones, mapped, kitNotes, _suggestedLane);
        if (ActualHeight > 0) FitKitHeight(); // an extra pad row may have come or gone
        RefreshPending();
        RefreshUnassigned();
        if (_barPad is { } bar) { if (bar < _zones.Count) OpenPad(bar); else HidePadBar(); } // the bar stays on its pad after an edit
    }

    /// <summary>Pending lanes: notice strip, lane dots, key boxes and highway. After every key or note edit.</summary>
    private void RefreshPending()
    {
        _pending = Layouts.Pending(_s.Profile, _s.Kit);
        var byLane = _pending.ToDictionary(p => p.Lane);
        foreach (var (i, (dot, key, _)) in _laneUi)
        {
            var p = byLane.GetValueOrDefault(_lanes[i].Name);
            dot.Visibility = p is null ? Visibility.Collapsed : Visibility.Visible;
            dot.ToolTip = p is null ? null : Tf($"{_lanes[i].Name} can't be played yet: {(p.NoNote && p.NoKey ? Tr("no note and no key") : p.NoNote ? Tr("no note") : Tr("no key"))}.");
            if (p is { NoKey: true }) key.BorderBrush = Warn; else key.ClearValue(BorderBrushProperty);
        }
        RefreshSetup(); // before FitCells: a mark takes room beside the name
        _out.Build(_layout, _lanes.Select(l =>
        {
            var p = byLane.GetValueOrDefault(l.Name);
            return new GameOutputView.LaneState(_s.Profile.Keys.GetValueOrDefault(l.Actions[0], ""), p?.NoNote == true, p?.NoKey == true);
        }).ToList(), OutWidth);
        _out.Select(_selLanes);
        FitCells(); // a pending dot can change what fits beside the name

        _pendingBar.Visibility = _pending.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var noNote = _pending.Where(p => p.NoNote).Select(p => p.Lane).ToList();
        var noKey = _pending.Where(p => p.NoKey).Select(p => p.Lane).ToList();
        var parts = new List<string>();
        if (noNote.Count > 0) parts.Add(noNote.Count == 1 ? Tf($"{noNote[0]} has no note") : Tf($"{And(noNote)} have no note"));
        if (noKey.Count > 0) parts.Add(noKey.Count == 1 ? Tf($"{noKey[0]} has no key") : Tf($"{And(noKey)} have no key"));
        string why = string.Join("; ", parts);
        _pendingText.Text = _pending.Count == 1 ? Tf($"1 lane can't be played yet. {why}.") : Tf($"{_pending.Count} lanes can't be played yet. {why}.");
        int n = _sugg.Select(x => x.Action).Distinct().Count();
        _acceptAll.Content = n == 1 ? Tr("Accept 1 suggestion") : Tf($"Accept {n} suggestions");
        _acceptAll.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;

        static string And(List<string> xs) => string.Join(", ", xs.Take(xs.Count - 1)) + Tr(" and ") + xs[^1];
    }

    /// <summary>
    /// Setup step 3: Configured (no pending) and Tested (a real hit reached the lane) counts, the next thing to do, and
    /// a mark per lane: ✓ tested, ○ configured but not hit yet (the amber dot already marks pending). Accepting a
    /// suggestion configures a lane; only a hit tests it. After edits and when a lane gets its first hit, never per tick.
    /// </summary>
    private void RefreshSetup()
    {
        bool on = _tested is not null && _setupShown;
        _setupBar.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        _shownDirty = null; // Save is Primary only without the strip: one Primary per screen (Tick)
        var tested = _tested is null ? [] : Setup.TestedLanes(_s.Profile, _s.Kit, _tested).ToHashSet();
        var pending = _pending.Select(p => p.Lane).ToHashSet();
        foreach (var (i, (_, _, mark)) in _laneUi)
        {
            bool hit = tested.Contains(_lanes[i].Name);
            mark.Text = !on || _lanes[i].Optional ? "" : hit ? "✓" : pending.Contains(_lanes[i].Name) ? "" : "○";
            mark.Foreground = hit ? Good : Muted;
            mark.ToolTip = hit ? Tr("Tested: a hit reached this lane") : Tr("Configured: hit the pad to test it");
            mark.Visibility = mark.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        }
        if (!on) return;
        var required = _lanes.Where(l => !l.Optional).ToList();
        int n = required.Count;
        var missing = required.Select(l => l.Name).Where(l => !tested.Contains(l)).ToList();
        bool ready = _setupReady = missing.Count == 0 && _pending.Count == 0;
        _setupTitle.Text = ready ? Tr("Ready to play") : Tr("Test your pads");
        _setupProgress.Text = Tf($"Configured {n - _pending.Count}/{n}  ·  Tested {n - missing.Count}/{n}");
        string hitEach = Tr("Hit each pad once. A lane gets a ✓ when a hit reaches it.");
        _setupHelp.Text = ready && !_s.HotkeyRegistered ? Tf($"{Hotkey.Description} is used by another program, so turn Output on here first, then click into the game.")
            : ready ? Tf($"Click into the game first, then press {Hotkey.Description} to turn output on. Press it again to stop.")
            : missing.Count == 0 ? Tr("Every lane was hit. The lanes with an amber dot still need a key.")
            : missing.Count == n ? Tf($"{hitEach} Output stays off while you test.")
            : Tf($"{hitEach} Not yet: {string.Join(", ", missing)}.");
    }

    private void FinishSetup()
    {
        if (!Save()) return; // the status says why; the setup stays
        _tested = null;
        AppSettings.SaveSetup(null);
        RefreshSetup();
        _status.Text += Tr(" Setup finished.");
    }

    private UIElement LaneGroup(int lane, IReadOnlyList<ActionBinding> actions)
    {
        var l = _lanes[lane];
        var rows = new StackPanel { Margin = new Thickness(0, 3, 0, 3) };
        foreach (var action in l.Actions)
        {
            var a = actions.First(x => x.Name == action);
            foreach (var c in a.Controls) rows.Children.Add(NoteRowUi(lane, a, c));
        }
        foreach (var g in _sugg.Where(x => l.Actions.Contains(x.Action)).GroupBy(x => x.Action))
            rows.Children.Add(SuggestionRow(g.Key, g.Select(x => x.Note).ToList(), g.All(x => x.FromKit)));
        if (rows.Children.Count == 0)
            rows.Children.Add(Pad(T(l.Optional ? Tr("Optional. Press +, then hit the pad or pedal that will turn it on.") : Tr("No note yet. Press + and hit a pad."), 12, Muted), left: 13, top: 6, bottom: 6));

        // ---- output cell: lane name (+ drum and cymbal glyphs when both feed it, pending dot) | + | key ----
        var keyBox = new TextBox { Text = _s.Profile.Keys.GetValueOrDefault(l.Actions[0], ""), Width = l.Optional ? 88 : 60 /* "Backspace" */, Height = 24, FontFamily = Mono, FontSize = 12, Tag = "key", ToolTip = Tr("Keyboard key: A-Z, Space, Backspace, D0-D9, F1... Empty = no key.") };
        AutomationProperties.SetName(keyBox, Tf($"Key for {l.Name}"));
        keyBox.LostFocus += (_, _) => SetKey(lane, keyBox);
        keyBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) SetKey(lane, keyBox); };
        var add = Btn("+", (_, _) => StartLearn(l.Actions[0], null), 24, variant: "Ghost");
        add.Height = 24;
        add.Padding = new Thickness(0);
        add.ToolTip = Tf($"Add a note to {l.Name}: then hit the pad");
        AutomationProperties.SetName(add, Tf($"Add note to {l.Name}"));
        var dot = new Ellipse { Width = 7, Height = 7, Fill = Warn, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        // Left-aligned dock: glyphs and dot sit right after the name and keep their room; trimming is the last resort.
        var name = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Children = { DockRight(dot) } };
        var title = T(l.Name, 14, Fg, bold: true);
        title.FontFamily = Ui; // measured before it joins the window (FitCell)
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.ToolTip = string.Join(", ", l.Actions.Select(ActionName)); // the YARG actions behind the lane
        StackPanel? glyphs = null;
        if (l.Actions.Count > 1)
            name.Children.Add(DockRight(glyphs = new StackPanel { Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { Glyph(false), Glyph(true) }, ToolTip = Tr("Drum and cymbal notes feed this lane") }));
        var mark = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        name.Children.Add(DockRight(mark)); // setup step 3: ✓ / ○ (RefreshSetup)
        name.Children.Add(title);
        var controls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { Pad(add, right: 4), keyBox } };
        // Row 0 is one note row high (32), so the name lines up with the first note; + and the key drop to row 1 only when the name needs the room (FitCell).
        var cellBody = new Grid { Margin = new Thickness(10, 2, 6, 2), VerticalAlignment = VerticalAlignment.Top, Children = { name, controls } };
        cellBody.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cellBody.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cellBody.RowDefinitions.Add(new RowDefinition { Height = new GridLength(32) });
        cellBody.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        controls.Height = 32;
        _laneCells.Add((name, controls, glyphs));
        var frame = new Border { BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent, CornerRadius = new CornerRadius(0, 4, 4, 0), Child = cellBody, Background = Brushes.Transparent };
        frame.MouseLeftButtonDown += (_, _) => SelectLane(lane);
        var cell = new Border { BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = LaneColor(l.Actions[0]), Child = frame, Tag = "lane", Width = OutWidth };
        _outCols.Add(cell);
        _cells[lane] = frame;
        _laneUi[lane] = (dot, keyBox, mark);

        var body = new Grid { Children = { rows, cell } };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(cell, 1);
        // The border stays transparent; it turns accent while this lane waits for a pad (learn).
        var group = new Border
        {
            Margin = new Thickness(0, 0, 0, 6), Background = Surface1, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Child = body,
        };
        _groups[lane] = group;
        return group;
    }

    /// <summary>
    /// Lane cell fit, on build, resize across NarrowFrom and pending changes (never per tick): the drum/cymbal glyph pair
    /// stacks in the narrow column, and + and the key move under the name when name, glyphs and dot need their room.
    /// </summary>
    private void FitCells()
    {
        const double strip = 3 + 2 + 16, gap = 4; // lane strip, frame, cell margins
        foreach (var (name, ctl, glyphs) in _laneCells)
        {
            double controls = 24 + 4 + ((FrameworkElement)ctl.Children[1]).Width; // + and key
            if (glyphs is not null) glyphs.Orientation = _narrow == true ? Orientation.Vertical : Orientation.Horizontal;
            name.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            bool below = name.DesiredSize.Width > OutWidth - strip - controls - gap;
            Grid.SetRow(ctl, below ? 1 : 0);
            Grid.SetColumn(ctl, below ? 0 : 1);
            Grid.SetColumnSpan(ctl, below ? 2 : 1);
            ctl.HorizontalAlignment = HorizontalAlignment.Right;
        }
    }

    // Drum = rounded box in the drum rim colour, cymbal = flat ellipse in bronze: the strokes of the kit drawing.
    private static readonly Geometry DrumGlyph = Frozen(new RectangleGeometry(new Rect(1.5, 1.5, 11, 7), 2, 2)),
        CymbalGlyph = Frozen(new EllipseGeometry(new Point(7, 5), 6.5, 1.8));
    private static Geometry Frozen(Geometry g) { g.Freeze(); return g; }
    private static Path Glyph(bool cymbal) => new()
    {
        Data = cymbal ? CymbalGlyph : DrumGlyph, Stroke = cymbal ? Bronze : DividerStrong, StrokeThickness = 1.2, Width = 14, Height = 10,
        Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>The pad that sends the note: its name, "Name?" in grey for a General MIDI suggestion, or "no pad".</summary>
    private StackPanel PadCell(int note, Brush color)
    {
        int i = _padOfNote[note];
        var pad = i >= 0 ? _zones[i] : null;
        bool suggested = pad is not null && _s.Kit.IsSuggested(i, note);
        var name = T(_padText[note], 13, pad is null ? Muted : suggested ? Fg2 : color);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { Glyph(pad?.Cymbal == true), name },
            ToolTip = pad is null ? Tf($"Note {note} is in no pad: add it to one from NO PAD, or with a pad's + Zone. Its lanes work either way")
                : suggested ? Tf($"Pad name guessed from General MIDI for note {note} ({pad.Name}), not confirmed. The note works in its lanes either way: confirming only labels the drawing.")
                : Tf($"{pad.Name}: zones {string.Join(", ", pad.Notes.Select(n => n.ToString("000")))}"),
        };
    }

    /// <summary>
    /// One note: [pad] [note] [meter value verdict | min velocity | debounce] [Re-learn Delete]. Columns have fixed
    /// widths shared with the header; narrow windows wrap min velocity and debounce under the meter.
    /// </summary>
    private UIElement NoteRowUi(int lane, ActionBinding a, ControlBinding c)
    {
        var id = new TextBlock { FontFamily = Mono, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, ToolTip = Tf($"MIDI note {c.Note} ({ActionName(a.Name)})") };
        id.Inlines.Add(new Run($"{c.Note:000}") { Foreground = Fg });
        id.Inlines.Add(new Run($" {Velocity.NoteName(c.Note)}") { Foreground = Fg2, FontSize = 12 });

        var relearn = Btn(Tr("Re-learn"), (_, _) => StartLearn(a.Name, c.Note), 0, variant: "Ghost");
        var delete = Btn(Tr("Delete"), (_, _) => RemoveNote(a.Name, c.Note), 0, variant: "Danger");
        relearn.Height = delete.Height = 24;
        relearn.FontSize = delete.FontSize = 12;
        relearn.ToolTip = Tr("Replace this note: hit the new pad");
        delete.ToolTip = Tr("Remove this note from the lane");
        AutomationProperties.SetName(relearn, Tf($"Re-learn note {c.Note}")); // visible label first, then which row
        AutomationProperties.SetName(delete, Tf($"Delete note {c.Note}"));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Height = 32, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Right, Children = { relearn, delete } };

        // Live: velocity meter with the Min velocity mark, last value, verdict. Placeholders until the first strike.
        var meter = new Grid { Width = BarWidth, Height = 12, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent, ToolTip = Tr("Last velocity. The mark is Min velocity.") };
        var fill = new Rectangle { Height = 6, RadiusX = 3, RadiusY = 3, Fill = Muted, Width = 0, HorizontalAlignment = HorizontalAlignment.Left };
        var marker = new Rectangle { Fill = Accent, Width = 2, Height = 12, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(BarWidth * c.MinVelocity / 127, 0, 0, 0) };
        meter.Children.Add(new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Surface3 });
        meter.Children.Add(fill);
        meter.Children.Add(marker);
        var value = new TextBlock { Text = "—", FontFamily = Mono, FontSize = 12, Foreground = Muted, Width = 28, TextAlignment = TextAlignment.Right, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var verdict = T(Tr("no hit yet"), 12, Muted);
        verdict.Width = HitCol - BarWidth - 8 - 28 - 8;
        verdict.TextTrimming = TextTrimming.CharacterEllipsis;
        var live = new StackPanel { Orientation = Orientation.Horizontal, Height = 32, Width = HitCol, Children = { meter, value, verdict } };

        // The YARG press point is a column in wide windows and a tooltip on the Min velocity column otherwise.
        string yarg = c.YargPressPoint is null ? $"YARG ≈ {c.MinVelocity / 127f:0.0000000}" : $"YARG {c.YargPressPoint}";
        var yargText = T(yarg, 12, Muted);
        yargText.Width = YargCol - 6;
        yargText.Margin = new Thickness(6, 0, 0, 0);
        yargText.TextTrimming = TextTrimming.CharacterEllipsis;
        yargText.Visibility = _wide == true ? Visibility.Visible : Visibility.Collapsed;
        _yarg.Add(yargText);
        NoteRow? row = null;
        StackPanel? minColumn = null;
        minColumn = SliderBox(Tf($"Min velocity, note {c.Note}"), c.MinVelocity, 1, 127, yargText, v =>
        {
            marker.Margin = new Thickness(BarWidth * v / 127, 0, 0, 0);
            row!.MinVelocity = v;
            yargText.Text = $"YARG ≈ {v / 127f:0.0000000}";
            minColumn!.ToolTip = Tf($"Min velocity: weaker strikes are ignored. {yargText.Text}");
            UpdateNote(a.Name, c.Note, x => x with { MinVelocity = v, YargPressPoint = null });
        });
        minColumn.Width = _wide == true ? MinCol + YargCol : MinCol;
        minColumn.ToolTip = Tf($"Min velocity: weaker strikes are ignored. {yarg}");
        _minCols.Add(minColumn);
        var debounce = SliderBox(Tf($"Debounce ms, note {c.Note}"), (int)c.DebounceMs, 0, 200, T("ms", 12, Muted), v =>
        {
            row!.DebounceMs = v;
            UpdateNote(a.Name, c.Note, x => x with { DebounceMs = v });
        });
        debounce.Width = DebCol;
        debounce.ToolTip = Tf($"Debounce: repeats of this note sooner than this are ignored (mode {c.Mode})");

        var grid = Columns(PadCell(c.Note, Fg), id, new WrapPanel { Children = { live, minColumn, debounce } }, actions);
        var root = new Border { BorderThickness = new Thickness(2, 0, 0, 0), BorderBrush = Brushes.Transparent, Padding = new Thickness(8, 0, 4, 0), Child = grid, Background = Brushes.Transparent };
        row = new NoteRow { Bar = fill, Value = value, Verdict = verdict, Root = root, MinVelocity = c.MinVelocity, DebounceMs = c.DebounceMs, Note = c.Note, Lane = lane };
        _rows[(a.Name, c.Note)] = row;
        if (_lastHit.TryGetValue((a.Name, c.Note), out var last)) { ShowHit(row, last.Velocity, last.Result); row.FlashedAt = DateTime.MinValue; } // the next Tick greys it
        return root;
    }

    /// <summary>Notes proposed for an empty action, from the kit itself or a General MIDI guess: never bound until Accept,
    /// never shown as confirmed.</summary>
    private UIElement SuggestionRow(string action, List<int> notes, bool fromKit)
    {
        var tag = new Border
        {
            BorderBrush = DividerStrong, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(5, 0, 5, 1), Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center, Child = T(fromKit ? Tr("FROM YOUR KIT") : Tr("GM SUGGESTION"), 10, Fg2, bold: true),
            ToolTip = fromKit ? Tr("This kit already says which pad sends these notes: a zone you saved, or a lane of another mode.") : Tr("General MIDI guess: most kits send these notes from this pad."),
        };
        // [tag][chips] then the hint, which wraps under the chips only when it does not fit beside them.
        var chips = new StackPanel { Orientation = Orientation.Horizontal, Height = 32, Children = { tag } };
        var line = new WrapPanel { VerticalAlignment = VerticalAlignment.Top, Children = { chips } };
        for (int i = 0; i < notes.Count; i++)
        {
            var chip = new Grid { Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = Tf($"Note {notes[i]} ({Velocity.NoteName(notes[i])})") };
            chip.Children.Add(new Rectangle { Stroke = DividerStrong, StrokeDashArray = [3, 2], RadiusX = 3, RadiusY = 3 });
            chip.Children.Add(new TextBlock { Text = $"{notes[i]:000}", FontFamily = Mono, FontSize = 12, Margin = new Thickness(6, 1, 6, 2), Foreground = i == 0 ? Fg : Muted, FontWeight = i == 0 ? FontWeights.SemiBold : FontWeights.Normal });
            chips.Children.Add(chip);
        }
        var hint = T(fromKit ? Tr("hit the pad to check") : Tr("not confirmed · hit the pad to check"), 12, Muted);
        hint.TextTrimming = TextTrimming.CharacterEllipsis;
        hint.Margin = new Thickness(4, 0, 0, 0);
        hint.Padding = new Thickness(0, 4, 0, 4); // a 24 px line when it wraps under the chips
        line.Children.Add(hint);

        var accept = Btn(Tr("Accept"), (_, _) => Accept(_sugg.Where(x => x.Action == action)), 0);
        var learn = Btn(Tr("Learn"), (_, _) => StartLearn(action, null), 0, variant: "Ghost");
        accept.Height = learn.Height = 24;
        accept.FontSize = learn.FontSize = 12;
        accept.ToolTip = Tf($"Bind these notes (min velocity {Setup.NewNoteMinVelocity}, debounce {Setup.NewNoteDebounceMs} ms; a note another lane already has keeps its own). Hit the pad to check, Re-learn fixes a wrong one.");
        learn.ToolTip = Tr("Ignore the suggestion: hit the pad to bind its own note");
        AutomationProperties.SetName(accept, Tf($"Accept suggested notes for {Friendly(action)}"));
        AutomationProperties.SetName(learn, Tf($"Learn a note for {Friendly(action)}"));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Height = 32, Children = { Pad(accept, right: 4), learn } };

        var pad = PadCell(notes[0], Fg2);
        pad.VerticalAlignment = VerticalAlignment.Top;
        pad.Height = 32;
        var grid = Columns(pad, new Border(), new WrapPanel(), buttons);
        grid.MinHeight = 32;
        Grid.SetColumn(line, 1);
        Grid.SetColumnSpan(line, 2);
        grid.Children.Add(line);
        return new Border { BorderThickness = new Thickness(2, 0, 0, 0), BorderBrush = Brushes.Transparent, Padding = new Thickness(8, 0, 4, 0), Child = grid };
    }

    private static StackPanel SliderBox(string name, int value, int min, int max, UIElement extra, Action<int> changed)
    {
        var slider = new Slider { Minimum = min, Maximum = max, Value = value, Width = 76, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
        var box = new TextBox { Text = value.ToString(), Width = 40, Height = 24, FontFamily = Mono, FontSize = 12, TextAlignment = TextAlignment.Right, Margin = new Thickness(6, 0, 4, 0) };
        AutomationProperties.SetName(slider, name);
        AutomationProperties.SetName(box, Tf($"{name} value"));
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
        return new StackPanel { Orientation = Orientation.Horizontal, Height = 32, Children = { slider, box, extra } };
    }

    // ---------- selection: pad <-> lane ----------

    private void SelectPad(int pad)
    {
        if (_sel == $"p{pad}") Select(null, [], [], _ => false);
        else OpenPad(pad);
    }

    private void SelectLane(int lane)
    {
        if (_sel == $"l{lane}") { Select(null, [], [], _ => false); return; }
        var pads = _rows.Values.Where(r => r.Lane == lane).Select(r => _kit.PadIndex(r.Note)).Where(i => i >= 0).ToHashSet();
        Select($"l{lane}", pads, [lane], r => r.Lane == lane);
    }

    /// <summary>Accent on the pads, the lanes (cell and gem) and the note rows that link them. Never rebuilds anything.</summary>
    private void Select(string? key, HashSet<int> pads, HashSet<int> lanes, Func<NoteRow, bool> rows)
    {
        if (key is null || key[0] != 'p') HidePadBar();
        _sel = key;
        _kit.Select(pads);
        _out.Select(_selLanes = lanes);
        foreach (var (i, frame) in _cells) frame.BorderBrush = lanes.Contains(i) ? Accent : Brushes.Transparent;
        foreach (var r in _rows.Values)
        {
            bool on = rows(r);
            r.Root.BorderBrush = on ? Accent : Brushes.Transparent;
            r.Root.Background = on ? Surface2 : Brushes.Transparent;
        }
    }

    // ---------- pad bar ----------

    /// <summary>Selects the pad (accent on it, its lanes and rows) and shows its bar in the SIGNAL strip's place.</summary>
    private void OpenPad(int pad)
    {
        var zones = _zones[pad].Notes;
        var lanes = _rows.Values.Where(r => zones.Contains(r.Note)).Select(r => r.Lane).ToHashSet();
        Select($"p{pad}", [pad], lanes, r => zones.Contains(r.Note));
        _barPad = pad;
        var confirmed = _s.Kit.PadList[pad].Notes;
        string name = _zones[pad].Name;
        _padName.Text = name;
        _padName.ToolTip = confirmed.Count == 0 && zones.Count > 0
            ? Tf($"{name}: no zone confirmed yet. The dashed notes are General MIDI guesses; their lanes work either way.")
            : $"{name}: {(confirmed.Count == 0 ? Tr("no zone yet") : Tr("zones ") + string.Join(", ", confirmed.Select(n => n.ToString("000"))))}";

        _padChips.Clear();
        foreach (int n in zones)
        {
            bool suggested = !confirmed.Contains(n);
            _padChips.Add(ZoneChip(pad, n, suggested), $"{n:000}{(suggested ? "?" : "")} · {Feeds(n)}", t => OpenMenu(t, ZoneMenu(pad, n, suggested, t)));
        }
        if (zones.Count == 0) _padChips.Add(T(Tr("no zone yet · + Zone, then hit it"), 12, Muted), "", null);

        _padButtons.Children.Clear();
        if (confirmed.Count == 0 && zones.Count > 0)
            _padButtons.Children.Add(BarButton(Tr("Save as zones"), () => ConfirmZones(pad, zones), Tf($"Label {Notes(zones)} as zones of {name} on the drawing. Nothing is tested and lanes, keys and hits stay the same. Until then they are General MIDI guesses."), variant: null));
        _padButtons.Children.Add(BarButton(Tr("Rename"), () => RenamePad(pad), Tf($"Rename {name}")));
        _padButtons.Children.Add(BarButton(Tr("+ Zone"), () => StartZone(pad), Tr("Add a zone: then hit it (head, rim, edge, bell). Keys are not sent while waiting."), variant: null));
        var link = BarButton(Tr("Link to lane ▾"), null, confirmed.Count > 0 ? Tf($"Link {Notes(confirmed)} to a lane") : Tr("Save or add a zone first"), variant: null);
        link.Click += (_, _) => OpenMenu(link, LaneItems(confirmed));
        link.IsEnabled = confirmed.Count > 0;
        ToolTipService.SetShowOnDisabled(link, true);
        _padButtons.Children.Add(link);
        if (_zones[pad].Piece == PadPiece.Extra) _padButtons.Children.Add(BarButton(Tr("Delete"), () => DeletePad(pad), Tf($"Delete the pad {name}. Its notes stay on their lanes."), variant: "Danger"));

        var fed = lanes.Order().ToList();
        _padOut.BorderBrush = fed.Count > 0 ? LaneColor(_lanes[fed[0]].Actions[0]) : Divider;
        _padFeeds.Text = fed.Count == 0 ? Tr("feeds no lane") : Tr("feeds ") + string.Join(", ", fed.Select(i => _lanes[i].Name));
        _padFeeds.Foreground = fed.Count == 0 ? Muted : Fg;
        _padFeeds.ToolTip = _padFeeds.Text;

        _signalBand.Visibility = Visibility.Collapsed;
        _padBand.Visibility = Visibility.Visible;
        _padChips.Fit(_padChips.Host.ActualWidth); // 0 while hidden: SizeChanged fits it once shown
        ShowEditing(true); // pads belong to the whole kit: say who else gets the edit
    }

    /// <summary>Back to the SIGNAL strip, which kept the last strike.</summary>
    private void HidePadBar()
    {
        if (_barPad is null) return;
        _barPad = null;
        StopZone();
        _padBand.Visibility = Visibility.Collapsed;
        _signalBand.Visibility = Visibility.Visible;
        ShowEditing(null);
    }

    private static Button BarButton(string text, Action? click, string tip, string? variant = "Ghost")
    {
        var b = Btn(text, (_, _) => click?.Invoke(), 0, variant: variant);
        b.Height = 26;
        b.FontSize = 12;
        b.Margin = new Thickness(4, 0, 0, 0);
        b.ToolTip = tip;
        return b;
    }

    private static string Notes(IEnumerable<int> notes) => string.Join(", ", notes.Select(n => n.ToString("000")));

    /// <summary>Lanes the note feeds, by name, or "no lane".</summary>
    private string Feeds(int note)
    {
        var lanes = LanesOf(note).Select(i => _lanes[i].Name).ToList();
        return lanes.Count == 0 ? Tr("no lane") : string.Join(", ", lanes);
    }

    private IEnumerable<int> LanesOf(int note) => _rows.Values.Where(r => r.Note == note).Select(r => r.Lane).Distinct().Order();

    /// <summary>Note chip: dashed with "?" for a suggestion, solid for a zone (with × to take it off the pad), and a dot
    /// in the colour of each lane it feeds.</summary>
    private FrameworkElement ZoneChip(int pad, int note, bool suggested)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 1, suggested ? 6 : 2, 2) };
        content.Children.Add(new TextBlock { Text = suggested ? $"{note:000}?" : $"{note:000}", FontFamily = Mono, FontSize = 12, Foreground = suggested ? Fg2 : Fg, VerticalAlignment = VerticalAlignment.Center });
        foreach (int lane in LanesOf(note)) content.Children.Add(LaneDot(lane));
        if (!suggested)
        {
            var x = Btn("×", (_, _) => RemoveZone(note), 16, variant: "Ghost");
            x.Height = 16;
            x.Padding = new Thickness(0);
            x.FontSize = 11;
            x.Margin = new Thickness(3, 0, 0, 0);
            x.ToolTip = Tf($"Take {note:000} off {_zones[pad].Name}. Its lanes keep it.");
            AutomationProperties.SetName(x, Tf($"Remove zone {note}"));
            content.Children.Add(x);
        }
        var chip = Chip(content, suggested);
        chip.ToolTip = suggested
            ? Tf($"Note {NoteText[note]}: General MIDI guess for {_zones[pad].Name}, not confirmed. Feeds {Feeds(note)} either way.")
            : Tf($"Note {NoteText[note]}: zone of {_zones[pad].Name}. Feeds {Feeds(note)}.");
        chip.MouseLeftButtonUp += (_, e) => { OpenMenu(chip, ZoneMenu(pad, note, suggested, chip)); e.Handled = true; };
        return chip;
    }

    private static Grid Chip(UIElement content, bool dashed)
    {
        var chip = new Grid { Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, Background = Brushes.Transparent };
        var frame = new Rectangle { Stroke = DividerStrong, RadiusX = 3, RadiusY = 3 };
        if (dashed) frame.StrokeDashArray = [3, 2];
        chip.Children.Add(frame);
        chip.Children.Add(content);
        return chip;
    }

    private Ellipse LaneDot(int lane) => new()
    {
        Width = 6, Height = 6, Fill = LaneColor(_lanes[lane].Actions[0]), Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = _lanes[lane].Name,
    };

    private IEnumerable<object> ZoneMenu(int pad, int note, bool suggested, UIElement at)
    {
        string name = _zones[pad].Name;
        yield return Heading(Tf($"Note {NoteText[note]} · feeds {Feeds(note)}"));
        if (suggested) yield return Item(Tf($"Save as a zone of {name}"), () => ConfirmZones(pad, [note]), Tr("Labels the drawing only: the note's lanes and keys stay the same"));
        yield return Item(Tr("Link to lane…"), () => Then(at, () => LaneItems([note])));
        if (!suggested) yield return Item(Tf($"Remove from {name}"), () => RemoveZone(note), Tr("Its lanes keep the note: the zone only says which pad sends it"));
    }

    // ---------- menus ----------

    private void OpenMenu(UIElement at, IEnumerable<object> items) => OpenMenu(at, items, null);

    private void OpenMenu(UIElement at, IEnumerable<object> items, Action? closed)
    {
        var menu = new ContextMenu { Resources = Resources, PlacementTarget = at, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var item in items) menu.Items.Add(item);
        if (closed is not null) menu.Closed += (_, _) => closed();
        menu.IsOpen = true;
    }

    /// <summary>A second menu, opened once the first one has closed (the theme's menus have no submenus).</summary>
    private void Then(UIElement at, Func<IEnumerable<object>> items) => Dispatcher.BeginInvoke(() => OpenMenu(at, items()), DispatcherPriority.Input);

    private static MenuItem Item(object header, Action? click, string? tip = null)
    {
        var m = new MenuItem { Header = header, ToolTip = tip };
        if (click is null) m.IsEnabled = false;
        else m.Click += (_, _) => click();
        return m;
    }

    private static MenuItem Heading(string text, double top = 0) => Item(new TextBlock { Text = text, FontSize = 12, Foreground = Muted, Margin = new Thickness(0, top, 0, 0) }, null);

    /// <summary>
    /// Lanes to link the notes to. Notes no lane has: one list. Notes a lane has: Move (they then feed only the lane
    /// picked) or Also link (their lanes keep them: one hit presses several keys), never one of them by surprise.
    /// </summary>
    private IEnumerable<object> LaneItems(IReadOnlyList<int> notes)
    {
        var linked = _rows.Values.Where(r => notes.Contains(r.Note)).Select(r => r.Lane).Distinct().Order().ToList();
        yield return Heading(Tf($"Link {Notes(notes)} to"));
        if (linked.Count == 0)
        {
            for (int i = 0; i < _lanes.Count; i++) yield return LaneItem(notes, i, replace: false, done: false);
            yield break;
        }
        string now = string.Join(", ", linked.Select(i => _lanes[i].Name));
        yield return Heading(Tf($"MOVE · feeds only the lane picked (now {now})"), 6);
        for (int i = 0; i < _lanes.Count; i++)
            yield return LaneItem(notes, i, replace: true, done: linked.Count == 1 && linked[0] == i && notes.All(n => LanesOf(n).Contains(i)));
        yield return Heading(Tr("ALSO LINK · keeps its lanes: one hit, several keys"), 6);
        for (int i = 0; i < _lanes.Count; i++)
            if (!linked.Contains(i)) yield return LaneItem(notes, i, replace: false, done: false);
    }

    private MenuItem LaneItem(IReadOnlyList<int> notes, int lane, bool replace, bool done)
    {
        var l = _lanes[lane];
        var row = new Grid();
        foreach (var w in new[] { 16.0, 140, 72 }) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
        var dot = LaneDot(lane);
        dot.Margin = new Thickness(0);
        var name = T(l.Name + (done ? "  ✓" : ""), 13, done ? Muted : Fg);
        var key = new TextBlock { Text = _s.Profile.Keys.GetValueOrDefault(l.Actions[0], ""), FontFamily = Mono, FontSize = 12, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(name, 1);
        Grid.SetColumn(key, 2);
        row.Children.Add(dot);
        row.Children.Add(name);
        row.Children.Add(key);
        string what = Notes(notes);
        return Item(row, done ? null : () => LinkNotes(notes, lane, replace),
            replace ? Tf($"{what} will feed only {l.Name}") : Tf($"{l.Name} also gets {what}: one hit presses every lane's key"));
    }

    // ---------- pad and zone edits (kit edits: shared by every profile on this kit) ----------

    /// <summary>replaced: a note of the lane that leaves it for the new ones, which take its filters (Re-learn).</summary>
    private void LinkNotes(IReadOnlyList<int> notes, int lane, bool replace, int? replaced = null)
    {
        var l = _lanes[lane];
        var others = _lanes.Where((_, i) => i != lane).SelectMany(x => x.Actions).ToList();
        var inLane = _s.Kit.Actions.Where(a => l.Actions.Contains(a.Name)).SelectMany(a => a.Controls).Select(c => c.Note).ToHashSet();
        var moved = replace ? notes.SelectMany(LanesOf).Where(i => i != lane).Distinct().Select(i => _lanes[i]).ToList() : [];
        if (replace) _s.Kit.Unlink(notes, others);
        _s.Kit.Link(notes.Where(n => !inLane.Contains(n)).ToList(), l.Actions[0]); // a note already in the lane (its cymbal action too) stays where it is
        if (replaced is { } old) _s.Kit.Unlink([old], l.Actions);
        _dirty = true;
        _s.Apply();
        Done($"{Notes(notes)} → {l.Name}{(moved.Count > 0 ? Tf($" (moved from {string.Join(", ", moved.Select(m => m.Name))})") : "")}.", WholeKit([.. l.Actions, .. moved.SelectMany(m => m.Actions)]));
        BuildCards();
    }

    private void ConfirmZones(int pad, IReadOnlyList<int> notes)
    {
        foreach (int n in notes.ToList()) _s.Kit.AddZone(pad, n);
        _dirty = true;
        Done(notes.Count == 1 ? Tf($"{_zones[pad].Name}: {Notes(notes)} saved as a zone (drawing labels, not tested). Lanes and keys unchanged.")
            : Tf($"{_zones[pad].Name}: {Notes(notes)} saved as zones (drawing labels, not tested). Lanes and keys unchanged."));
        BuildCards();
    }

    private void RemoveZone(int note)
    {
        string name = _padOfNote[note] is var p and >= 0 ? _zones[p].Name : Tr("its pad");
        _s.Kit.RemoveZone(note);
        _dirty = true;
        Done(Tf($"{note:000} taken off {name}; its lanes keep it."));
        BuildCards();
    }

    private void AddToPad(int pad, int note)
    {
        int from = _s.Kit.AddZone(pad, note);
        _dirty = true;
        Done(Tf($"{NoteText[note]} added to {_zones[pad].Name}{(from >= 0 ? Tf($" (moved from {_zones[from].Name})") : "")}."));
        BuildCards();
    }

    private void RenamePad(int pad)
    {
        var box = new TextBox { Text = _zones[pad].Name, Width = 260 };
        AutomationProperties.SetName(box, Tr("Pad name"));
        if (!Ask(Tr("Rename pad"), new StackPanel { Children = { T(Tr("Name"), 12, Fg2), Pad(box, top: 4, right: 0) } }, box,
                () => box.Text.Trim() == "" ? Tr("Type a name.") : null)) return;
        if (box.Text.Trim() == _zones[pad].Name) return; // unchanged: a translated default name must not reach the file
        _s.Kit.RenamePad(pad, box.Text);
        _dirty = true;
        Done(Tf($"Pad renamed {box.Text.Trim()}."));
        BuildCards();
    }

    /// <summary>A pad of its own for a note no pad sends (third tom, second crash, cowbell), drawn under the kit.</summary>
    private void CreatePad(int note)
    {
        var name = new TextBox { Width = 260 };
        var kind = new ComboBox { Width = 260, Margin = new Thickness(0, 4, 0, 0), ItemsSource = new[] { Tr("Drum (tom, snare)"), Tr("Cymbal (crash, china, splash)"), Tr("Percussion (cowbell, block)") }, SelectedIndex = 0 };
        var noteBox = new TextBox { Text = note.ToString(), Width = 60, FontFamily = Mono, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(name, Tr("Pad name"));
        AutomationProperties.SetName(kind, Tr("Pad type"));
        AutomationProperties.SetName(noteBox, Tr("MIDI note"));
        var body = new StackPanel
        {
            Children =
            {
                T(Tr("Name"), 12, Fg2), Pad(name, top: 4, right: 0),
                Pad(T(Tr("Type"), 12, Fg2), top: 10), kind,
                Pad(T(Tr("MIDI note (0-127)"), 12, Fg2), top: 10), Pad(noteBox, top: 4, right: 0),
            },
        };
        int n = note;
        if (!Ask(Tr("Create new pad"), body, name, () =>
            name.Text.Trim() == "" ? Tr("Type a name.")
            : !int.TryParse(noteBox.Text.Trim(), out n) || n is < 0 or > 127 ? Tr("The note is a number from 0 to 127.")
            : null)) return;
        string from = _padOfNote[n] is var p and >= 0 && !_s.Kit.IsSuggested(p, n) ? Tf($" (moved from {_zones[p].Name})") : "";
        _barPad = _s.Kit.CreatePad(name.Text, (PadKind)kind.SelectedIndex, n);
        _dirty = true;
        Done(Tf($"Pad {name.Text.Trim()} created with note {n:000}{from}. It is drawn under the kit."));
        BuildCards();
    }

    private void DeletePad(int pad)
    {
        string name = _zones[pad].Name;
        if (MessageBox.Show(this, Tf($"Delete the pad {name}? Its notes stay on their lanes."), "MIDI Drum Mapper", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        HidePadBar();
        _s.Kit.DeletePad(pad);
        _dirty = true;
        Done(Tf($"Pad {name} deleted; its notes stay on their lanes."));
        BuildCards();
    }

    private void StartZone(int pad)
    {
        _learn = null;
        _zoneLearn = pad;
        _s.Learning = true; // the strike that teaches the zone never reaches the game
        _padIn.BorderBrush = Accent;
        _status.Text = Tf($"Keys not sent · hit the zone for {_zones[pad].Name} · Esc cancels");
        _status.Foreground = Accent;
    }

    private void StopZone()
    {
        if (_zoneLearn is null) return;
        _zoneLearn = null;
        _s.Learning = _learn is not null;
        _padIn.BorderBrush = Brushes.Transparent;
        _status.Foreground = Fg2;
    }

    // ---------- unassigned notes ----------

    /// <summary>A note no pad sends: a chip the first time (the only rebuild), then only its count changes.</summary>
    private void CountUnassigned(int note)
    {
        if (_unHits.TryGetValue(note, out int hits))
        {
            _unHits[note] = ++hits;
            if (_unCount.TryGetValue(note, out var count)) count.Text = " ×" + Numbers[Math.Min(hits, 127)];
            return;
        }
        _unHits[note] = 1;
        _unassigned.Add(note);
        RefreshUnassigned();
    }

    private void RefreshUnassigned()
    {
        foreach (int n in _unassigned.Where(n => _padOfNote[n] >= 0).ToList()) { _unassigned.Remove(n); _unHits.Remove(n); } // on a pad now
        _unChips.Clear();
        _unCount.Clear();
        foreach (int n in _unassigned)
        {
            int note = n;
            var count = new TextBlock { Text = " ×" + Numbers[Math.Min(_unHits[n], 127)], FontFamily = Mono, FontSize = 12, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center };
            _unCount[n] = count;
            var content = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 1, 6, 2), Children = { new TextBlock { Text = $"{n:000}", FontFamily = Mono, FontSize = 12, VerticalAlignment = VerticalAlignment.Center }, count } };
            foreach (int lane in LanesOf(n)) content.Children.Add(LaneDot(lane));
            var chip = Chip(content, dashed: true);
            chip.ToolTip = Tf($"Note {NoteText[n]}: no pad sends it. Feeds {Feeds(n)}. Click to add it to a pad, make a pad of it or link it to a lane.");
            chip.MouseLeftButtonUp += (_, e) => { OpenMenu(chip, UnassignedMenu(note, chip)); e.Handled = true; };
            _unChips.Add(chip, $"{n:000} · {Feeds(n)}", t => OpenMenu(t, UnassignedMenu(note, t)));
        }
        _unRow.Visibility = _unassigned.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        FitUnassigned();
    }

    private void FitUnassigned() => _unChips.Fit(Math.Max(60, _capRow.ActualWidth * 0.6 - 100)); // the kit caption keeps 40%

    private IEnumerable<object> UnassignedMenu(int note, UIElement at)
    {
        int hits = _unHits.GetValueOrDefault(note);
        bool full = _s.Kit.PadList.Count(p => p.Piece == PadPiece.Extra) >= DrumKit.MaxExtraPads;
        yield return Heading(hits == 1 ? Tf($"Note {NoteText[note]} · 1 hit · feeds {Feeds(note)}") : Tf($"Note {NoteText[note]} · {hits} hits · feeds {Feeds(note)}"));
        yield return Item(Tr("Add to pad…"), () => Then(at, () => PadItems(note)), Tr("Another zone of a pad (rim, edge, bell)"));
        yield return Item(Tr("Create new pad…"), full ? null : () => CreatePad(note),
            full ? Tf($"{DrumKit.MaxExtraPads} extra pads at most") : Tr("A pad of its own (third tom, second crash, cowbell), drawn under the kit"));
        yield return Item(Tr("Link to lane…"), () => Then(at, () => LaneItems([note])));
    }

    private IEnumerable<object> PadItems(int note)
    {
        yield return Heading(Tf($"Add {note:000} to"));
        for (int i = 0; i < _zones.Count; i++)
        {
            int pad = i;
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var zones = new TextBlock { Text = Notes(_s.Kit.PadList[i].Notes), FontFamily = Mono, FontSize = 12, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(zones, 1);
            row.Children.Add(T(_zones[i].Name, 13, Fg));
            row.Children.Add(zones);
            yield return Item(row, () => AddToPad(pad, note));
        }
    }

    /// <summary>Status line after a kit edit: what changed, and which other profiles get it.</summary>
    private void Done(string text, bool wholeKit = true)
    {
        var rest = Affected(wholeKit);
        _status.Text = text + (rest.Count == 0 ? "" : Tf($"  {(wholeKit ? Tr("Whole kit") : LaneNotes)}: also applies to {string.Join(", ", rest)}."));
        _status.ToolTip = _status.Text;
    }

    /// <summary>The other profiles an edit reaches. Pads, MIDI input, channel and kick: every profile on the kit. A lane's
    /// notes and filters: those of the same group, since each group has its own actions.</summary>
    private List<string> Affected(bool wholeKit) => _kitUsers
        .Where(u => u.Name != System.IO.Path.GetFileNameWithoutExtension(_s.Profile.FilePath) && (wholeKit || u.Group == _s.Profile.Group)).Select(u => u.Name).ToList();

    /// <summary>True when one of the actions is shared by every group (the kick).</summary>
    private bool WholeKit(IEnumerable<string> actions) => _s.Kit.Actions.Any(a => a.Group is null && actions.Contains(a.Name));

    private string LaneNotes => _s.Profile.Group switch { DrumGroup.FiveLane => Tr("5-lane notes"), DrumGroup.FourLane => Tr("4-lane notes"), var g => Tf($"{g} notes") };

    /// <summary>The kit caption: how many profiles share the kit; in amber, the ones that get the edit while a kit setting
    /// has the focus or the pad bar is open. wholeKit: see <see cref="Affected"/>; null: nothing is being edited.</summary>
    private void ShowEditing(bool? wholeKit)
    {
        if (_barPad is not null) wholeKit = true;
        var rest = wholeKit is { } all ? Affected(all) : [];
        _capShared.Foreground = rest.Count > 0 ? Warn : Muted;
        // Only the other profiles, at most three by name: fits from 760 px (the caption tooltip says what is shared).
        string names = string.Join(", ", rest.Take(3)) + (rest.Count > 3 ? Tf($" +{rest.Count - 3} more") : "");
        _capShared.Text = rest.Count > 0 ? Tf($"  ·  {(wholeKit == true ? Tr("whole kit") : LaneNotes)}: also applies to {names}")
            : _kitUsers.Count > 1 ? Tf($"  ·  used by {_kitUsers.Count} profiles") : Tr("  ·  used by this profile only");
    }

    /// <summary>Profiles next to this one that use the same drum kit file (this one included).</summary>
    private List<(string Name, DrumGroup Group)> KitUsers()
    {
        var users = new List<(string, DrumGroup)>();
        foreach (var f in Directory.GetFiles(System.IO.Path.GetDirectoryName(_s.Profile.FilePath)!, "*.json").Order())
        {
            try { if (Profile.Load(f) is var p && string.Equals(p.DrumsPath, _s.Profile.DrumsPath, StringComparison.OrdinalIgnoreCase)) users.Add((System.IO.Path.GetFileNameWithoutExtension(f), p.Group)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException) { } // not a profile
        }
        return users;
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
        Done(Tf($"Note {note} removed from {LaneName(action)}."), WholeKit([action]));
        BuildCards();
    }

    private void Accept(IEnumerable<Suggestion> suggestions)
    {
        var list = suggestions.ToList();
        if (list.Count == 0) return;
        Layouts.AcceptSuggestions(_s.Kit, list);
        _dirty = true;
        _s.Apply();
        BuildCards();
        Done(list.Count == 1 ? Tr("1 note added. Hit each pad to check.") : Tf($"{list.Count} notes added. Hit each pad to check.") /* short: the profiles it also applies to follow */, WholeKit(list.Select(x => x.Action)));
    }

    /// <summary>The action behind a lane, as YARG calls it; Star Power is ours, so it goes by the game's name for it.</summary>
    private string ActionName(string action) => _laneOf.TryGetValue(action, out int i) && _lanes[i].Optional ? _lanes[i].Name.ToUpperInvariant() : Friendly(action);

    private string LaneName(string action) => _laneOf.TryGetValue(action, out int i) ? _lanes[i].Name : Friendly(action);

    private void StartLearn(string action, int? replace)
    {
        StopZone();
        _learn = (action, replace);
        _s.Learning = true; // the strike that teaches the note never reaches the game
        _status.Text = Tf($"Keys not sent · hit the pad for {LaneName(action)}{(replace is null ? "" : Tf($" (replaces note {replace})"))} · Esc cancels");
    }

    private void Learn(int note)
    {
        var (action, replace) = _learn!.Value;
        _learn = null;
        _s.Learning = false;
        var a = _s.Kit.Actions.First(x => x.Name == action);
        if (a.Controls.Any(c => c.Note == note && c.Note != replace))
        {
            _status.Text = Tf($"Note {note} is already in {LaneName(action)}.");
            return;
        }
        // Star Power on a pad that already plays: the user says which, never both by surprise.
        if (_lanes[_laneOf[action]].Optional && note != replace && LanesOf(note).Any())
        {
            AskLink(note, _laneOf[action], replace);
            return;
        }
        // A new note copies the action's first note's filters, else the new-note defaults.
        var template = a.Controls.FirstOrDefault() ?? Setup.NewNote(note);
        UpdateAction(action, x => x with
        {
            Controls = replace is null
                ? [.. x.Controls, template with { Note = note }]
                : x.Controls.Select(c => c.Note == replace ? c with { Note = note } : c).ToList(),
        });
        Done(Tf($"Note {note} ({Velocity.NoteName(note)}) → {LaneName(action)}."), WholeKit([action]));
        BuildCards();
    }

    /// <summary>The Move / Also link choice of <see cref="LaneItems"/> for one lane. Closing it changes nothing.</summary>
    private void AskLink(int note, int lane, int? replaced)
    {
        string name = _lanes[lane].Name, now = Feeds(note);
        string ask = _status.Text = Tf($"Note {note} already feeds {now}. Pick what to do; Esc changes nothing.");
        OpenMenu(_groups[lane],
        [
            Heading(Tf($"Note {NoteText[note]} already feeds {now}")),
            Item(Tf($"Move to {name}"), () => LinkNotes([note], lane, replace: true, replaced), Tf($"{now} no longer gets it")),
            Item(Tf($"Also link to {name}"), () => LinkNotes([note], lane, replace: false, replaced), Tr("One hit presses every lane's key")),
        ], () => { if (_status.Text == ask) _status.Text = Tf($"Nothing changed: note {note} still feeds {now}."); });
    }

    /// <summary>
    /// The lane's key goes to its own action and to the other actions of the lane that already have a key (an older
    /// 4 Lanes profile keeps cymbal and drum on the same key, so it stays 4 Lanes).
    /// </summary>
    private void SetKey(int lane, TextBox box)
    {
        string name = box.Text.Trim();
        var keys = _s.Profile.Keys;
        var actions = _lanes[lane].Actions.Where((a, i) => i == 0 || keys.ContainsKey(a)).ToList();
        if (name == keys.GetValueOrDefault(actions[0], "")) return;
        var old = actions.ToDictionary(a => a, a => keys.GetValueOrDefault(a));
        foreach (var a in actions) keys[a] = name;
        try
        {
            _s.Apply();
            _dirty = true;
            RefreshPending();
        }
        catch (InvalidDataException ex)
        {
            foreach (var (a, k) in old) { if (k is null) keys.Remove(a); else keys[a] = k; }
            box.BorderBrush = Bad;
            _status.Text = ex.Message;
        }
    }

    // ---------- profile and MIDI input ----------

    private static string AnyDevice => Tr("First MIDI input"); // filter null: MidiSource opens the first input found

    private string ProfileDir => System.IO.Path.GetDirectoryName(_s.Profile.FilePath)!;

    /// <summary>The game profiles next to the current one (e.g. 4-lane and 5-lane).</summary>
    private void FillProfiles()
    {
        _filling = true;
        _profiles.Items.Clear();
        foreach (var f in Directory.GetFiles(ProfileDir, "*.json").Order())
            _profiles.Items.Add(System.IO.Path.GetFileNameWithoutExtension(f));
        _profiles.SelectedItem = System.IO.Path.GetFileNameWithoutExtension(_s.Profile.FilePath);
        _filling = false;
    }

    private void SwitchProfile()
    {
        if (_filling || _profiles.SelectedItem is not string name) return;
        string path = System.IO.Path.Combine(ProfileDir, name + ".json");
        if (string.Equals(path, _s.Profile.FilePath, StringComparison.OrdinalIgnoreCase)) return;
        _next = path;
        Close(); // OnClosing may ask to save; Cancel there keeps this window and profile
    }

    /// <summary>Before a profile file operation: save or drop unsaved edits. False = cancelled.</summary>
    private bool SaveFirst()
    {
        if (!_dirty) return true;
        var answer = MessageBox.Show(this, Tr("Save changes to the drum kit and profile first?"), "MIDI Drum Mapper", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Cancel) return false;
        if (answer == MessageBoxResult.Yes) return Save();
        _dirty = false; // No: this window closes without them
        _dropped = true;
        return true;
    }

    /// <summary>New profile on the same drum kit: the setup's layout and keys step, written next to this profile.</summary>
    private void NewProfile()
    {
        if (SaveFirst() && SetupWindow.NewProfile(this, _s) is { } path) Open(path);
    }

    private IEnumerable<object> LanguageItems()
    {
        string open = AppSettings.Language();
        foreach (var (language, name, saved) in new[]
        {
            (Lang.English, "English", "The app will open in English next time."),
            (Lang.Brazilian, "Português (Brasil)", "O programa vai abrir em português na próxima vez."),
        })
            yield return Item(language == open ? name + "  ✓" : name, language == open ? null : () => { AppSettings.SaveLanguage(language); _status.Text = saved; });
    }

    /// <summary>Modal, like Support Project: opened by the button in the tab bar or by the menu, never by itself.</summary>
    private void OpenUpdates()
    {
        _dropped = false;
        new UpdateWindow(this, Updater.Current, _s, SaveFirst).ShowDialog();
        if (Updater.Current.State.Step == UpdateStep.Closing) { Close(); return; }
        AppSettings.SaveUpdatingTo(null);
        _dirty |= _dropped; // the update didn't start, so the edits not saved can still be
        _focusTab();
    }

    /// <summary>The setup from step 1; runs after this window closes, so the MIDI input is free. Cancel comes back here.</summary>
    private void NewDrumKit()
    {
        if (SaveFirst()) Open(NewKit);
    }

    private void Duplicate()
    {
        if (!SaveFirst() || AskName(Tr("Duplicate profile"), System.IO.Path.GetFileNameWithoutExtension(_s.Profile.FilePath) + Tr(" copy")) is not { } path) return;
        if (Write(() => { var p = Profile.Load(_s.Profile.FilePath); p.Name = System.IO.Path.GetFileNameWithoutExtension(path); p.SaveAs(path); })) Open(path);
    }

    /// <summary>Writes the profile under the new name, then removes the old file (never before the new one exists).</summary>
    private void Rename()
    {
        if (!SaveFirst() || AskName(Tr("Rename profile"), System.IO.Path.GetFileNameWithoutExtension(_s.Profile.FilePath)) is not { } path) return;
        string old = _s.Profile.FilePath;
        if (Write(() => { var p = Profile.Load(old); p.Name = System.IO.Path.GetFileNameWithoutExtension(path); p.SaveAs(path); File.Delete(old); })) Open(path);
    }

    private void OpenProfile()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = Tr("Open a game profile"), Filter = Tr("Game profile (*.json)|*.json"), InitialDirectory = ProfileDir };
        if (dialog.ShowDialog(this) == true) Open(dialog.FileName);
    }

    private void Open(string path)
    {
        _next = path;
        Close(); // OnClosing asks about unsaved edits
    }

    private bool Write(Action write)
    {
        try { write(); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            _status.Text = Tf($"Profile not written: {ex.Message}");
            return false;
        }
    }

    /// <summary>Asks a profile name; returns the new file's path next to this profile, or null. Refuses existing files.</summary>
    private string? AskName(string title, string initial)
    {
        var box = new TextBox { Text = initial, Width = 260 };
        AutomationProperties.SetName(box, Tr("Profile name"));
        var body = new StackPanel { Children = { T(Tr("Name"), 12, Fg2), Pad(box, top: 4, right: 0) } };
        string path = "";
        return Ask(title, body, box, () =>
        {
            string name = box.Text.Trim();
            path = System.IO.Path.Combine(ProfileDir, name + ".json");
            return name == "" || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 ? Tr("Type a name a file can have.")
                : File.Exists(path) ? Tf($"{name}.json already exists.")
                : null;
        }) ? path : null;
    }

    /// <summary>Small modal dialog: body, an error line, OK and Cancel. check returns the error to show, or null to accept.</summary>
    private bool Ask(string title, UIElement body, TextBox focus, Func<string?> check)
    {
        var error = T("", 12, Bad);
        error.Margin = new Thickness(0, 6, 0, 0);
        var dialog = new Window
        {
            Title = title, Owner = this, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false, Background = Bg, Foreground = Fg, FontFamily = Ui, FontSize = 13, Resources = CreateResources(),
        };
        UseDarkTitleBar(dialog);
        var ok = Btn("OK", (_, _) =>
        {
            if (check() is { } message) error.Text = message;
            else dialog.DialogResult = true;
        }, 72, variant: "Primary");
        ok.IsDefault = true;
        var cancel = Btn(Tr("Cancel"), (_, _) => dialog.DialogResult = false, 72);
        cancel.IsCancel = true;
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Children = { body, error, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0), Children = { Pad(ok, right: 8), cancel } } },
        };
        dialog.Loaded += (_, _) => { focus.Focus(); focus.SelectAll(); };
        return dialog.ShowDialog() == true;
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
            _status.Text = Tf($"Saved {System.IO.Path.GetFileName(_s.Profile.DrumsPath)} and {System.IO.Path.GetFileName(_s.Profile.FilePath)}.");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status.Text = Tf($"Save failed: {ex.Message}");
            return false;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_dirty)
        {
            var answer = MessageBox.Show(this, Tr("Save changes to the drum kit and profile?"), "MIDI Drum Mapper", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Cancel || (answer == MessageBoxResult.Yes && !Save()))
            {
                e.Cancel = true;
                _next = null; // a profile switch was cancelled too: show the current profile again
                FillProfiles();
                return;
            }
        }
        _s.UiAttached = false;
        _s.Learning = false;
        base.OnClosing(e);
    }

    // ---------- live ----------

    /// <summary>The row an outcome belongs to. A written 4 Lanes layout reports cymbal notes on the drum action.</summary>
    private NoteRow? RowOf(string action, int note)
    {
        if (_rows.TryGetValue((action, note), out var row)) return row;
        if (!_laneOf.TryGetValue(action, out int lane)) return null;
        foreach (var a in _lanes[lane].Actions) if (_rows.TryGetValue((a, note), out row)) return row;
        return null;
    }

    /// <summary>SIGNAL strip: note › pad › verdict with the numbers that decided it | lane and key (or why nothing was sent).</summary>
    private void ShowSignal(UiEvent ev)
    {
        int main = Array.FindIndex(ev.Outcomes, o => o.Result == HitResult.Hit);
        if (main < 0 && ev.Outcomes.Length > 0) main = 0;
        if (_signalIdle.Visibility == Visibility.Visible) { _signalIdle.Visibility = Visibility.Collapsed; _signal.Visibility = Visibility.Visible; }
        // Two texts per strike (each changed TextBlock costs a measure): context, then the verdict with its numbers.
        _sMain.Text = string.Concat(Tr("note "), NoteText[ev.Note & 127], "   v ", Numbers[ev.Velocity & 127], "   ›   ", _sigPad[ev.Note & 127], "   ›   ");

        if (main < 0)
        {
            _sVerdict.Text = _suggestedLane.TryGetValue(ev.Note, out var lane) ? Tf($"not mapped   · {(lane.FromKit ? Tr("your kit") : Tr("GM"))} suggests {lane.Lane}") : Tr("not mapped");
            _sVerdict.Foreground = Fg2;
            SignalOut(null, Tr("no lane"), null);
            return;
        }
        var o = ev.Outcomes[main];
        var row = RowOf(o.Action, ev.Note);
        int min = row?.MinVelocity ?? 0;
        (string verdict, string detail, Brush color) = o.Result switch
        {
            HitResult.Hit => (Tr("HIT"), $"   {ev.Velocity} ≥ {min}", Good),
            HitResult.BelowVelocity => (Tr("too weak"), $"   {ev.Velocity} < {min}", Bad),
            HitResult.Debounced => (Tr("debounce"), Tf($" repeat within {row?.DebounceMs ?? 0} ms"), Warn),
            HitResult.ActionGate => (Tr("lane gate"), Tr(" another note of the lane within 5 ms"), Warn),
            HitResult.NoEdge => (Tr("no release"), Tr(" since the last hit"), Warn),
            _ => (o.Result.ToString(), "", Fg2),
        };
        _sVerdict.Text = verdict + detail;
        _sVerdict.Foreground = color;
        int hits = ev.Outcomes.Count(x => x.Result == HitResult.Hit);
        string laneName = LaneName(o.Action) + (hits > 1 ? $" +{hits - 1}" : "");
        // While learning, a hit is judged but never sent (Session.Learning).
        SignalOut(LaneColor(o.Action), laneName, o.Result == HitResult.Hit ? ev.Keys[main] ?? (_s.Learning ? Tr("not sent") : Tr("no key")) : Tr("not sent"));
    }

    private void SignalOut(Brush? color, string lane, string? key)
    {
        bool sent = key != Tr("not sent") && key != Tr("no key");
        _sigOut.BorderBrush = color ?? Divider;
        _sigLane.Text = lane;
        _sigLane.Foreground = color is null ? Muted : sent ? Fg : Fg2;
        _sigLane.FontWeight = color is null ? FontWeights.Normal : FontWeights.SemiBold;
        if (key is null) { _sigKeyCap.Visibility = Visibility.Collapsed; return; }
        _sigKeyCap.Visibility = Visibility.Visible;
        _sigKey.Text = key;
        _sigKey.Foreground = sent ? Fg : Muted;
        _sigKey.FontFamily = sent ? Mono : Ui;
        _sigKeyCap.BorderBrush = sent ? color : Brushes.Transparent;
        _sigKeyCap.Background = sent ? Surface2 : Brushes.Transparent;
    }

    /// <summary>A note row's live cells: velocity bar, value and verdict (hit, too weak, or rejected by timing).</summary>
    private static void ShowHit(NoteRow row, int velocity, HitResult result)
    {
        row.Bar.Width = BarWidth * velocity / 127;
        row.FlashedAt = DateTime.UtcNow;
        Brush color = result switch { HitResult.Hit => Good, HitResult.BelowVelocity => Bad, _ => Warn };
        row.Bar.Fill = color;
        row.Idle = false;
        row.Value.Text = Numbers[velocity & 127];
        row.Value.Foreground = Fg2;
        row.Verdict.FontWeight = FontWeights.SemiBold;
        row.Verdict.Foreground = color;
        row.Verdict.Text = result switch
        {
            HitResult.Hit => Tr("HIT"),
            HitResult.BelowVelocity => Tr("too weak"),
            HitResult.Debounced => Tr("debounce"),
            HitResult.ActionGate => Tr("lane gate"),
            HitResult.NoEdge => Tr("no release"),
            _ => result.ToString(),
        };
        row.Verdict.ToolTip = result switch
        {
            HitResult.BelowVelocity => Tf($"Too weak: {velocity} < {row.MinVelocity}"),
            HitResult.ActionGate => Tr("Lane gate: another note of this lane within 5 ms"),
            HitResult.NoEdge => Tr("No release since the last hit"),
            _ => row.Verdict.Text,
        };
    }

    private void Tick()
    {
        _s.Pump();
        while (_s.LogLines.TryDequeue(out var line)) { Console.WriteLine(line); _status.Text = line; _status.ToolTip = line; _diag.AddLog(line); }

        bool tested = false;
        while (_s.UiEvents.TryDequeue(out var ev))
        {
            _monitor.Add(ev);
            _kit.Led();
            if (!ev.Msg.IsNote || ev.Velocity == 0) continue; // releases and CC: monitor only
            _kit.Show(ev);
            ShowSignal(ev);
            if (_learn is not null) { Learn(ev.Note); continue; }
            if (_zoneLearn is { } zonePad) { StopZone(); AddToPad(zonePad, ev.Note); continue; }
            if (_padOfNote[ev.Note & 127] < 0) CountUnassigned(ev.Note & 127);
            for (int k = 0; k < ev.Outcomes.Length; k++)
            {
                var o = ev.Outcomes[k];
                if (o.Result == HitResult.Hit && _laneOf.TryGetValue(o.Action, out int lane)) _out.Light(lane);
                _lastHit[(o.Action, ev.Note)] = (ev.Velocity, o.Result);
                if (RowOf(o.Action, ev.Note) is { } row) ShowHit(row, ev.Velocity, o.Result);
                if (o.Result == HitResult.Hit && _tested is not null && _tested.Add((o.Action, ev.Note))) tested = true;
            }
        }
        if (tested) // a first hit on this note: progress and marks; kept for the next start (rare: once per note)
        {
            RefreshSetup();
            AppSettings.SaveSetup(new AppSettings.SetupState(_s.Profile.FilePath, _tested!.Select(h => $"{h.Action}:{h.Note}").ToList()));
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
        _out.Fade(now);

        // State below changes rarely: compare first, so the tick allocates nothing while nothing changes.
        bool on = _s.OutputEnabled;
        if (on != _shownOn || _dirty != _shownDirty)
        {
            if (on != _shownOn)
            {
                // Dry run never sends keys: its "on" is amber, never the green of a live output.
                bool dry = _s.DryRun;
                _output.Content = on ? dry ? Tr("DRY RUN ON") : Tr("OUTPUT ON") : Tr("OUTPUT OFF");
                _output.Background = on ? dry ? WarnBg : OutputOn : OutputOff;
                _output.Foreground = on ? dry ? Warn : OutputOnFg : OutputOffFg;
                _output.BorderBrush = on ? dry ? Warn : OutputOn : OutputOffLine;
                _liveStrip.Background = dry ? Warn : OutputOn;
                _liveStrip.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_dirty != _shownDirty)
            {
                _unsaved.Visibility = _dirty ? Visibility.Visible : Visibility.Collapsed;
                if (_dirty && _setupBar.Visibility != Visibility.Visible) _save.SetResourceReference(StyleProperty, "Primary"); else _save.ClearValue(StyleProperty);
                // Save & Finish is Primary once there is something to save or every lane is ready, not on an untouched start.
                if (_dirty || _setupReady) _finish.SetResourceReference(StyleProperty, "Primary"); else _finish.ClearValue(StyleProperty);
            }
            Title = $"MIDI Drum Mapper - {(on ? _s.DryRun ? Tr("DRY RUN ON") : Tr("OUTPUT ON") : Tr("output off"))}{(_dirty ? " *" : "")}";
            _shownOn = on;
            _shownDirty = _dirty;
        }
        bool open = _s.Midi.IsOpen;
        if (open != _shownOpen || !ReferenceEquals(_s.Midi.DeviceName, _shownDevice) || _s.Kit.Channel != _shownChannel)
        {
            _device.Text = open ? Tr("connected") : Tr("waiting for device");
            _conn.Fill = open ? Good : Bad;
            _conn.ToolTip = _device.ToolTip = open ? Tf($"{_s.Midi.DeviceName}  ·  ch {_s.Kit.Channel?.ToString() ?? Tr("all")}") : Tr("Waiting for the MIDI device...");
            _shownOpen = open;
            _shownDevice = _s.Midi.DeviceName;
            _shownChannel = _s.Kit.Channel;
        }
        if (_s.HoldMs != _shownHold) { _hold.Text = Tf($"{_s.HoldMs} ms"); _shownHold = _s.HoldMs; }
        int? learning = _learn is { } l && _laneOf.TryGetValue(l.Action, out int ll) ? ll : null;
        if (learning != _shownLearn)
        {
            if (_shownLearn is { } w && _groups.TryGetValue(w, out var was)) was.BorderBrush = Brushes.Transparent;
            if (learning is { } n && _groups.TryGetValue(n, out var now2)) now2.BorderBrush = Accent;
            _status.Foreground = _learn is null ? Fg2 : Accent;
            _shownLearn = learning;
        }
        _rec.Visibility = _s.RecordingPath is null ? Visibility.Collapsed : Visibility.Visible;
        if ((now - _lastStats).TotalMilliseconds > 250)
        {
            var st = _s.Stats;
            long failures = Interlocked.Read(ref st.SendFailures);
            _sumCounts.Text = Tf(Grouping, $"{Interlocked.Read(ref st.Received):N0} messages · {Interlocked.Read(ref st.Hits):N0} hits · ");
            _sumFailures.Text = Tf(Grouping, $"{failures:N0} send failures");
            _sumFailures.Foreground = failures > 0 ? Bad : Muted;
            _sumLatency.Text = " · " + st.LatencyText(Tf);
            _stats.ToolTip = st.Text(Tf);
            _diag.Refresh();
            Updater.Current.WindowOpened();
            if (Updater.Current.TakeNote() is { } note) _s.Log(note); // after the MIDI input's line, which would cover it
            Updater.Current.Tick(quiet: !on && _s.RecordingPath is null);
            if (Updater.Current.State is var update && !ReferenceEquals(update, _shownUpdate)) UpdateWindow.ShowEntry(_update, _shownUpdate = update);
#if UPDATE_TEST
            if (_shownUpdate is { Step: UpdateStep.Available, Error: null } && OwnedWindows.Count == 0) Dispatcher.BeginInvoke(OpenUpdates);
#endif
            _lastStats = now;
        }
    }
}
