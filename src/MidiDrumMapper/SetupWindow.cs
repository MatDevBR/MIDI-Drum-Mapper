using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MidiDrumMapper.Core;
using static MidiDrumMapper.Theme;

namespace MidiDrumMapper;

/// <summary>
/// First use, steps 1 and 2 (step 3 is the Mapping window): the MIDI input the kit is on, then the game mode and
/// keys. Nothing is written before "Create and test pads". Also the profile list when the last profile is gone, and
/// step 2 alone for "New profile…". 720 × 700 so nothing jumps between steps;
/// lower only on a screen without that room, where the page scrolls. docs/design/DESIGN_SYSTEM.md (Setup).
/// </summary>
sealed class SetupWindow : Window
{
    /// <summary>Profile: the file to open. Created: written here (Mapping then shows step 3). Note: a line for Mapping's status.</summary>
    public sealed record Result(string Profile, bool Created, string? Note);

    private static readonly Dictionary<LayoutId, string> Short = new()
    {
        [LayoutId.FiveLane] = Tr("5 lanes + kick"), [LayoutId.FourLane] = Tr("4 lanes + kick"), [LayoutId.RockBandFourLane] = Tr("4 lanes + kick"), [LayoutId.ProDrums] = Tr("4 lanes + cymbals"),
    };
    private static readonly string[] StepNames = [Tr("Drum kit"), Tr("Game"), Tr("Test pads")];

    private readonly Session? _from; // New profile…: the session it starts from (its kit and folder)
    private readonly ContentControl _body = new();
    private readonly StackPanel _steps = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 0) },
        _footLeft = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center },
        _footRight = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _stepBar;
    private Result? _result;

    public static Result? Run(bool offerProfiles) => MappingWindow.OnSta(() =>
    {
        var w = new SetupWindow(null, null);
        var found = offerProfiles ? FindProfiles() : [];
        if (found.Count > 0) w.ShowProfiles(found, AppSettings.LastProfileDir() is not null);
        else w.ShowKit();
        w.Loaded += (_, _) => Updater.Current.WindowOpened();
        try { w.ShowDialog(); }
        finally
        {
            w.CloseProbe(); // every way out: the chosen input must be free when the Session opens it
            Dispatcher.CurrentDispatcher.InvokeShutdown();
        }
        return w._result;
    });

    /// <summary>"New profile…": step 2 alone, on the session's kit, written next to its profile. Returns the new file or null.</summary>
    public static string? NewProfile(Window owner, Session s)
    {
        var w = new SetupWindow(s, owner);
        w.ShowGame();
        w.ShowDialog();
        return w._result?.Profile;
    }

    private SetupWindow(Session? from, Window? owner)
    {
        _from = from;
        Title = from is null ? Tr("Set up MIDI Drum Mapper") : Tr("New profile");
        Resources = CreateResources();
        UseDarkTitleBar(this);
        Background = Bg;
        Foreground = Fg;
        FontFamily = Ui;
        FontSize = 13;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = owner is null ? ResizeMode.CanMinimize : ResizeMode.NoResize;
        Owner = owner;
        ShowInTaskbar = owner is null;
        WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;

        var headRight = from is null ? new TextBlock() : T(Tf($"Kit: {System.IO.Path.GetFileNameWithoutExtension(from.Profile.DrumsPath)}"), 12, Muted);
        DockPanel.SetDock(headRight, Dock.Right);
        var header = new Border
        {
            Background = Surface1, BorderBrush = Divider, BorderThickness = new Thickness(0, 0, 0, 1), Height = 44, Padding = new Thickness(16, 0, 16, 0),
            Child = new DockPanel { Children = { headRight, T(Title, 16, bold: true) } },
        };
        foreach (var name in StepNames)
        {
            var tab = new RadioButton { Content = name, IsHitTestVisible = false, Focusable = false };
            tab.SetResourceReference(StyleProperty, "Tab");
            _steps.Children.Add(tab);
        }
        _stepBar = new Border { BorderBrush = Divider, BorderThickness = new Thickness(0, 0, 0, 1), Child = _steps, Visibility = from is null ? Visibility.Visible : Visibility.Collapsed };
        DockPanel.SetDock(_footLeft, Dock.Left);
        DockPanel.SetDock(_footRight, Dock.Right);
        var footer = new Border
        {
            Background = Surface1, BorderBrush = Divider, BorderThickness = new Thickness(0, 1, 0, 0), Height = 56, Padding = new Thickness(12, 0, 16, 0),
            Child = new DockPanel { LastChildFill = false, Children = { _footLeft, _footRight } },
        };
        var root = new DockPanel { Width = 720, Height = Math.Min(700, SystemParameters.WorkArea.Height - 48) }; // 48: title bar and frame
        foreach (var top in new FrameworkElement[] { header, _stepBar }) { DockPanel.SetDock(top, Dock.Top); root.Children.Add(top); }
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        _body.Margin = new Thickness(20, 18, 20, 16);
        _body.Focusable = false;
        root.Children.Add(_body);
        Content = root;
        Closed += (_, _) => CloseProbe();
    }

    /// <summary>Shows a page: step (0-2) marks the step bar (-1: none), then the footer's left and right buttons.</summary>
    private void Show(int step, UIElement page, IEnumerable<UIElement> left, IEnumerable<UIElement> right)
    {
        _body.Content = page;
        for (int i = 0; i < _steps.Children.Count; i++)
        {
            var tab = (RadioButton)_steps.Children[i];
            tab.Content = i < step ? $"✓  {StepNames[i]}" : $"{i + 1}  {StepNames[i]}";
            tab.IsChecked = i == step;
        }
        if (_from is null) _stepBar.Visibility = step < 0 ? Visibility.Collapsed : Visibility.Visible;
        _footLeft.Children.Clear();
        _footRight.Children.Clear();
        foreach (var b in left) _footLeft.Children.Add(b);
        foreach (var b in right) _footRight.Children.Add(b);
    }

    private void Finish(string profile, bool created = false, string? note = null)
    {
        CloseProbe();
        _result = new Result(profile, created, note);
        Close();
    }

    private static StackPanel Heading(string title, string text) => new()
    {
        Margin = new Thickness(0, 0, 0, 14),
        Children = { T(title, 16, bold: true), Pad(new TextBlock { Text = text, FontSize = 13, Foreground = Fg2, TextWrapping = TextWrapping.Wrap }, top: 4, right: 0) },
    };

    /// <summary>The page at its own width; when it is taller than the window, the scroll bar sits in the right margin.</summary>
    private static ScrollViewer Scroll(StackPanel page)
    {
        page.Width = 680;
        page.HorizontalAlignment = HorizontalAlignment.Left;
        return new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(-3, 0, -16, 0), Padding = new Thickness(3, 3, 0, 0) };
    }

    private static T2 Docked<T2>(T2 e, Dock dock) where T2 : UIElement { DockPanel.SetDock(e, dock); return e; }

    private static Button Foot(string text, Action click, string? variant = null, double left = 8)
    {
        var b = Btn(text, (_, _) => click(), 0, variant: variant);
        b.Height = 32;
        b.Margin = new Thickness(left, 0, 0, 0);
        return b;
    }

    private static RadioButton Choice(object content, double height)
    {
        var r = new RadioButton { Content = content, Height = height, Margin = new Thickness(0, 0, 0, 4) };
        r.SetResourceReference(StyleProperty, "Choice");
        return r;
    }

    /// <summary>The red line under a form, with an optional "Use "X 2"" button that puts a free name in the box.</summary>
    private sealed class ErrorLine
    {
        public readonly TextBlock Text = new() { FontSize = 12, Foreground = Bad, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 470 };
        public readonly Button Fix = Btn("", (_, _) => { }, 0);
        public readonly StackPanel Panel;
        private TextBox? _box;
        private string _free = "";

        public ErrorLine()
        {
            Fix.Height = 26;
            Fix.Margin = new Thickness(10, 0, 0, 0);
            Fix.Click += (_, _) => { if (_box is not null) _box.Text = _free; };
            Panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0), Children = { Text, Fix } };
            Clear();
        }

        public void Show(string text, TextBox? box = null, string? free = null)
        {
            Text.Text = text;
            _box = box;
            _free = free ?? "";
            Fix.Content = Tf($"Use \"{free}\"");
            Fix.Visibility = free is null ? Visibility.Collapsed : Visibility.Visible;
            if (box is not null) box.BorderBrush = Bad;
            Panel.Visibility = Visibility.Visible;
        }

        public void Clear()
        {
            Panel.Visibility = Visibility.Collapsed;
            _box?.ClearValue(BorderBrushProperty);
        }
    }

    private static bool IsUserError(Exception ex) =>
        ex is InvalidDataException or IOException or UnauthorizedAccessException or JsonException or NotSupportedException or FormatException;

    private static string? BadName(string name) => name == "" || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 ? Tr("Type a name a file can have.") : null;

    private string? BrowseProfile()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = Tr("Open a game profile"), Filter = Tr("Game profile (*.json)|*.json"), InitialDirectory = AppPaths.ProfileDirs().FirstOrDefault() ?? "" };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    // ---------- profiles: the last profile is gone, others exist ----------

    private static List<(string Path, string Detail)> FindProfiles()
    {
        var found = new List<(string Path, string Detail, DateTime Written)>();
        foreach (var dir in AppPaths.ProfileDirs())
            foreach (var f in Directory.GetFiles(dir, "*.json"))
            {
                try
                {
                    var p = Profile.Load(f);
                    string layout = Layouts.Infer(p) is { } id ? Layouts.Get(id).Name : p.Group.ToString();
                    found.Add((f, Tf($"{layout} · kit {System.IO.Path.GetFileNameWithoutExtension(p.Drums)}"), File.GetLastWriteTimeUtc(f)));
                }
                catch (Exception ex) when (IsUserError(ex)) { } // not a readable profile: left out
            }
        // Same name in two folders (Documents and the fallback): the folder's plain name tells the rows apart, no path.
        var twice = found.GroupBy(x => System.IO.Path.GetFileName(x.Path), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        static string Where(string path)
        {
            string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(path))!; // the folder holding "profiles"
            return string.Equals(dir, AppPaths.Local, StringComparison.OrdinalIgnoreCase) ? Tr("in the app's folder")
                : string.Equals(dir, AppPaths.Roots[0], StringComparison.OrdinalIgnoreCase) ? Tr("in Documents")
                : Tf($"in {System.IO.Path.GetFileName(dir)}");
        }
        return found.OrderByDescending(x => x.Written)
            .Select(x => (x.Path, twice.Contains(System.IO.Path.GetFileName(x.Path)) ? $"{x.Detail} · {Where(x.Path)}" : x.Detail))
            .ToList();
    }

    private void ShowProfiles(List<(string Path, string Detail)> found, bool lost)
    {
        var list = new StackPanel();
        foreach (var (path, detail) in found)
        {
            var row = Choice(new StackPanel
            {
                Children = { T(System.IO.Path.GetFileNameWithoutExtension(path), 13, bold: true), T(detail, 12, Muted) },
            }, 52);
            row.ToolTip = path;
            row.Tag = path;
            row.MouseDoubleClick += (_, _) => Finish(path);
            list.Children.Add(row);
        }
        ((RadioButton)list.Children[0]).IsChecked = true;
        var page = new DockPanel
        {
            Children =
            {
                Docked(Heading(Tr("Open a profile"), lost ? Tr("The profile you used last time wasn't found. Pick one of yours, or set up a new drum kit.")
                    : Tr("Pick one of your profiles, or set up a new drum kit.")), Dock.Top),
                new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false },
            },
        };
        string? Chosen() => list.Children.OfType<RadioButton>().FirstOrDefault(r => r.IsChecked == true)?.Tag as string;
        Show(-1, page,
            [Foot(Tr("Browse…"), () => { if (BrowseProfile() is { } p) Finish(p); }, "Ghost", 0)],
            [Foot(Tr("Set up a new kit"), ShowKit), Foot(Tr("Open"), () => { if (Chosen() is { } p) Finish(p); }, "Primary")]);
    }

    // ---------- step 1: drum kit ----------

    private MidiProbe? _probe;
    private DispatcherTimer? _timer;
    private UIElement? _kitPage;
    private Button[] _kitLeft = [], _kitRight = [];
    private readonly StackPanel _inputs = new(), _noKit = new() { Margin = new Thickness(0, 0, 0, 10) };
    private StackPanel _kitHeading = null!;
    private static string HitText => Tr("Hit any pad. Your kit lights up and is picked for you.");
    private readonly Dictionary<string, (RadioButton Row, Ellipse Dot, TextBlock State)> _rows = [];
    private RadioButton? _laterRow;
    private readonly TextBox _kitName = new() { Width = 200 };
    private readonly ComboBox _channel = Combo(130);
    private readonly TextBlock _channelHint = T(Tr("found from your hits"), 12, Muted), _imported = new() { FontSize = 12, Foreground = Fg2, Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
    private readonly ErrorLine _kitError = new();
    private string? _device; // the chosen input's exact name; null = connect later
    private bool _manualInput, _autoPicked, _nameEdited, _channelManual, _quiet; // _quiet: a change made by code, not the user
    private YargBindSet? _yarg;
    private string? _yargPath;

    private static string DrumsDir => System.IO.Path.Combine(AppPaths.Roots[0], "drums");

    private void ShowKit()
    {
        _kitPage ??= BuildKitPage();
        _probe ??= new MidiProbe();
        RefreshInputs();
        _timer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Normal, (_, _) => RefreshInputs(), Dispatcher);
        _timer.Start();
        Show(0, _kitPage, _kitLeft, _kitRight);
    }

    private void CloseProbe()
    {
        _timer?.Stop();
        _probe?.Dispose();
        _probe = null;
    }

    private UIElement BuildKitPage()
    {
        _noKit.Children.Add(T(Tr("No drum kit found."), 13, bold: true));
        foreach (var line in new[]
        {
            Tr("Check that the kit's USB cable is plugged in and the module is turned on."),
            Tr("Some kits need a driver from the maker's website."),
            Tr("Close other music or game apps that may be using the kit."),
            Tr("This list updates by itself."),
        })
            _noKit.Children.Add(Pad(new TextBlock { Text = "•  " + line, FontSize = 12, Foreground = Fg2, TextWrapping = TextWrapping.Wrap }, top: 4, right: 0));

        AutomationProperties.SetName(_kitName, Tr("Kit name"));
        _kitName.TextChanged += (_, _) => { if (!_quiet) { _nameEdited = true; _kitError.Clear(); } };
        _channel.Items.Add(Tr("All channels"));
        for (int ch = 1; ch <= 16; ch++) _channel.Items.Add(ch.ToString(System.Globalization.CultureInfo.InvariantCulture));
        _channel.SelectedIndex = 0;
        _channel.SelectionChanged += (_, _) => { if (!_quiet) { _channelManual = true; _channelHint.Visibility = Visibility.Collapsed; } };
        _channel.ToolTip = Help.Tip(Help.Channel);
        AutomationProperties.SetName(_channel, Tr("Channel"));
        _channelHint.Visibility = Visibility.Collapsed;
        _channelHint.Margin = new Thickness(8, 0, 0, 0);
        var fields = new StackPanel
        {
            Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0),
            Children = { Pad(T(Tr("Kit name"), 12, Fg2), right: 8), Pad(_kitName, right: 24), Pad(T(Tr("Channel"), 12, Fg2), right: 8), _channel, Help.Icon(Tr("channel"), Help.Channel), _channelHint },
        };

        var page = new StackPanel
        {
            Children =
            {
                (_kitHeading = Heading(Tr("Connect your drum kit"), HitText)),
                _noKit, _inputs, fields, _imported, _kitError.Panel,
            },
        };
        _kitLeft =
        [
            Foot(Tr("Open a profile…"), () => { if (BrowseProfile() is { } p) Finish(p); }, "Ghost", 0),
            Foot(Tr("Import from YARG…"), ImportYarg, "Ghost", 4),
        ];
        _kitRight = [Foot(Tr("Continue"), ContinueKit, "Primary")];
        return Scroll(page);
    }

    /// <summary>Every 100 ms on step 1: inputs plugged or unplugged, busy, hit; the first hit picks its input once,
    /// unless the user already picked one.</summary>
    private void RefreshInputs()
    {
        if (_probe is null) return;
        if (_probe.Poll() || _rows.Count != _probe.Inputs.Count || _laterRow is null) BuildRows();
        foreach (var input in _probe.Inputs)
        {
            var (_, dot, state) = _rows[input.Name];
            (string text, Brush fg, Brush dotFill) = input.Busy ? (Tr("in use by another app"), Warn, Warn)
                : input.Channel > 0 ? (Tr("hit received"), Good, Good) : (Tr("waiting for a hit"), Muted, Surface3);
            if (state.Text == text) continue;
            state.Text = text;
            state.Foreground = fg;
            dot.Fill = dotFill;
            state.ToolTip = input.Busy ? Tr("Close other music or game apps, like YARG or a DAW, and it will connect.") : null;
        }
        if (!_manualInput && !_autoPicked && _probe.Inputs.FirstOrDefault(i => i.Channel > 0) is { } hit)
        {
            _autoPicked = true;
            Check(_rows[hit.Name].Row);
        }
        if (_device is not null && !_channelManual && _probe.Inputs.FirstOrDefault(i => i.Name == _device) is { Channel: > 0 } chosen && _channel.SelectedIndex != chosen.Channel)
        {
            _quiet = true;
            _channel.SelectedIndex = chosen.Channel;
            _quiet = false;
            _channelHint.Visibility = Visibility.Visible;
        }
    }

    private void BuildRows()
    {
        _inputs.Children.Clear();
        _rows.Clear();
        foreach (var input in _probe!.Inputs)
        {
            var dot = new Ellipse { Width = 7, Height = 7, Fill = Surface3, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            var state = T("", 12, Muted);
            var right = new StackPanel { Orientation = Orientation.Horizontal, Width = 170, Children = { dot, state } };
            var row = Choice(new DockPanel { Children = { Docked(right, Dock.Right), T(input.Name, 13, bold: true) } }, 40);
            row.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            string name = input.Name;
            row.Checked += (_, _) => Pick(name);
            _rows[name] = (row, dot, state);
            _inputs.Children.Add(row);
        }
        _laterRow = Choice(new DockPanel
        {
            Children = { Docked(new TextBlock { Text = Tr("pick it later in Mapping"), FontSize = 12, Foreground = Muted, Width = 170 }, Dock.Right), T(Tr("Connect my drum kit later"), 13, Fg2) },
        }, 40);
        _laterRow.Checked += (_, _) => Pick(null);
        _inputs.Children.Add(_laterRow);
        _noKit.Visibility = _probe.Inputs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ((TextBlock)_kitHeading.Children[1]).Text = _probe.Inputs.Count == 0 ? Tr("Your drum kit shows up here once it is connected.") : HitText;
        // Keep the choice across a rebuild; else the first input that isn't busy, else "later".
        var keep = _device is not null && _rows.TryGetValue(_device, out var r) ? r.Row
            : _probe.Inputs.FirstOrDefault(i => !i.Busy) is { } free ? _rows[free.Name].Row : _laterRow;
        Check(keep);
    }

    /// <summary>A choice made by code: not the user's, so a later first hit may still pick its input.</summary>
    private void Check(RadioButton row)
    {
        _quiet = true;
        row.IsChecked = true;
        _quiet = false;
        // Checked doesn't fire on a row already checked: still sync the fields
        Pick(row == _laterRow ? null : _rows.First(r => r.Value.Row == row).Key, byCode: true);
    }

    private void Pick(string? device, bool byCode = false)
    {
        if (!_quiet && !byCode) _manualInput = true;
        _device = device;
        _quiet = true;
        if (!_nameEdited) _kitName.Text = Setup.FreeName(DrumsDir, Setup.FileName(device ?? Tr("Drum kit")) is { Length: > 0 } n ? n : Tr("Drum kit"));
        if (device is null && !_channelManual) { _channel.SelectedIndex = 0; _channelHint.Visibility = Visibility.Collapsed; }
        _quiet = false;
    }

    private void ImportYarg()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = Tr("Import from YARG"), Filter = Tr("YARG bindings (*.yargbinds)|*.yargbinds") };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            _yarg = YargBindsImporter.Load(dialog.FileName);
            _yargPath = dialog.FileName;
            _imported.Text = Tf($"Imported {_yarg.Actions.Sum(a => a.Controls.Count)} notes from YARG.");
            _imported.Visibility = Visibility.Visible;
            _kitError.Clear();
        }
        catch (Exception ex) when (IsUserError(ex)) { _kitError.Show(Tf($"Can't import that file: {ex.Message}")); }
    }

    private void ContinueKit()
    {
        string name = _kitName.Text.Trim();
        if (BadName(name) is { } bad) { _kitError.Show(bad, _kitName); return; }
        if (File.Exists(System.IO.Path.Combine(DrumsDir, name + ".json")))
        {
            _kitError.Show(Tf($"A drum kit named \"{name}\" already exists."), _kitName, Setup.FreeName(DrumsDir, name));
            return;
        }
        _kitError.Clear();
        CloseProbe(); // step 2 doesn't listen; Back opens the inputs again
        ShowGame();
    }

    // ---------- step 2: game (also "New profile…") ----------

    private UIElement? _gamePage;
    private Button[] _gameLeft = [], _gameRight = [];
    private Button _create = null!;
    private Layout _layout = Layouts.FiveLane;
    private readonly Dictionary<LayoutId, Dictionary<string, string>> _keysOf = []; // edits survive a look at another mode
    private Dictionary<string, string> _keys = []; // the chosen mode's
    private readonly TextBox _profileName = new() { Width = 200 };
    private readonly UniformGrid _keyGrid = new() { Columns = 3, Margin = new Thickness(0, 10, 0, 0) };
    private readonly StackPanel _optionalKeys = new();
    private readonly TextBlock _modeName = T("", 13, bold: true), _keysState = T("", 12, Muted);
    private readonly Button _restore = Btn(Tr("Restore defaults"), (_, _) => { }, 0);
    private readonly ErrorLine _gameError = new();
    private bool _profileEdited;

    private string ProfilesDir => _from is null ? System.IO.Path.Combine(AppPaths.Roots[0], "profiles") : System.IO.Path.GetDirectoryName(_from.Profile.FilePath)!;

    private void ShowGame()
    {
        _gamePage ??= BuildGamePage();
        Show(1, _gamePage, _gameLeft, _gameRight);
    }

    private UIElement BuildGamePage()
    {
        var start = _from is not null && Layouts.Infer(_from.Profile) is { } id ? Layouts.Get(id) : Layouts.FiveLane;
        if (!start.Available) start = Layouts.RockBandFourLane; // from a Pro Drums profile: the same franchise and kit lanes
        // One Grid holds every card, so the arrow keys move through both franchises.
        var cards = new Grid();
        cards.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cards.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        foreach (var franchise in Layouts.All.GroupBy(l => l.Franchise))
        {
            if (cards.ColumnDefinitions.Count > 0) cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            var caption = T(franchise.Key.ToUpperInvariant(), 11, Muted, bold: true);
            caption.Margin = new Thickness(0, 0, 0, 6);
            Grid.SetColumn(caption, cards.ColumnDefinitions.Count);
            Grid.SetColumnSpan(caption, 2 * franchise.Count() - 1);
            cards.Children.Add(caption);
            foreach (var layout in franchise)
            {
                if (layout != franchise.First()) cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
                var card = ModeCard(layout);
                Grid.SetRow(card, 1);
                Grid.SetColumn(card, cards.ColumnDefinitions.Count);
                cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                cards.Children.Add(card);
                if (layout == start) card.IsChecked = true;
            }
        }

        AutomationProperties.SetName(_profileName, Tr("Profile name"));
        _profileName.TextChanged += (_, _) => { if (!_quiet) { _profileEdited = true; _gameError.Clear(); } };
        _restore.Height = 26;
        _restore.FontSize = 12;
        _restore.ToolTip = Tr("Put back this mode's default keys");
        _restore.Click += (_, _) => { _keysOf.Remove(_layout.Id); SelectLayout(_layout); };
        var keysHead = new DockPanel
        {
            Children =
            {
                Docked(new StackPanel { Orientation = Orientation.Horizontal, Children = { Pad(T(Tr("Profile name"), 12, Fg2), right: 8), _profileName } }, Dock.Right),
                new StackPanel { Orientation = Orientation.Horizontal, Children = { Pad(_modeName, right: 10), Pad(_keysState, right: 10), _restore } },
            },
        };
        var keys = new Border
        {
            Background = Surface1, CornerRadius = new CornerRadius(4), Padding = new Thickness(12), Margin = new Thickness(0, 12, 0, 0),
            Child = new StackPanel
            {
                Children = { keysHead, _keyGrid, _optionalKeys, Pad(T(Tr("To change a key, click its box and press the new one."), 12, Muted), top: 8, right: 0) },
            },
        };
        var page = new StackPanel
        {
            Children = { Heading(Tr("Pick your game"), Tr("Choose the game series, then the number of lanes it shows.")), cards, keys, _gameError.Panel },
        };
        if (_from is null)
        {
            _create = Foot(Tr("Create and test pads"), Create, "Primary");
            _gameRight = [Foot(Tr("Back"), ShowKit), _create];
        }
        else
        {
            _create = Foot(Tr("Create profile"), Create, "Primary");
            _gameRight = [Foot(Tr("Cancel"), Close), _create];
        }
        SelectLayout(start);
        return Scroll(page);
    }

    /// <summary>A mode: its name and lanes, over the top of the game highway in the lane colours (the keys are in the
    /// panel below). A mode not available yet is shown, dimmed, and can't be reached by mouse or keyboard.</summary>
    private RadioButton ModeCard(Layout layout)
    {
        var view = new GameOutputView { Width = 138, Height = 138.0 * 210 / 170 /* full size: the border cuts the keys off */, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -20, 0, 0) /* and the far end */, Opacity = layout.Available ? 1 : 0.35 };
        view.Build(layout, layout.Lanes.Select(_ => new GameOutputView.LaneState("", false, false)).ToList(), 170);
        var highway = new Border { Height = 84, ClipToBounds = true, Margin = new Thickness(-24, 0, 0, 0), Child = view }; // -24: under the radio ring too
        var text = new StackPanel { Margin = new Thickness(0, -3, 0, 0), Children = { T(layout.Mode, 14, bold: true), T(Short[layout.Id], 12, Fg2) } };
        if (!layout.Available) text.Children.Add(T(Tr("Coming later"), 12, Muted));
        var card = Choice(new DockPanel { Height = 146, Children = { Docked(highway, Dock.Bottom), text } }, 165);
        card.Padding = new Thickness(10, 9, 10, 8);
        card.VerticalContentAlignment = VerticalAlignment.Top; // the ring sits beside the name
        card.Margin = new Thickness(0);
        card.IsEnabled = layout.Available;
        AutomationProperties.SetName(card, layout.Available ? $"{layout.Name}: {Short[layout.Id]}" : Tf($"{layout.Name}: coming later. Separate drum and cymbal inputs."));
        card.Checked += (_, _) => SelectLayout(layout);
        return card;
    }

    /// <summary>A mode starts from its default keys, and keeps the user's until "Restore defaults".</summary>
    private void SelectLayout(Layout layout)
    {
        _layout = layout;
        if (!_keysOf.TryGetValue(layout.Id, out var keys)) _keysOf[layout.Id] = keys = new(layout.Keys);
        _keys = keys;
        _modeName.Text = layout.Name;
        BuildKeyGrid();
        ShowKeysState();
        // The mode's name, free in the profile folder, until the user types one.
        if (_profileEdited) return;
        _quiet = true;
        _profileName.Text = Setup.FreeName(ProfilesDir, Setup.FileName(layout.Name));
        _quiet = false;
    }

    private void ShowKeysState()
    {
        bool custom = _layout.Lanes.Any(l => _keys.GetValueOrDefault(l.Actions[0], "") != _layout.Keys.GetValueOrDefault(l.Actions[0], ""));
        _keysState.Text = custom ? Tr("custom keys") : Tr("default keys");
        _restore.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BuildKeyGrid()
    {
        _keyGrid.Children.Clear();
        _optionalKeys.Children.Clear();
        foreach (var lane in _layout.Lanes)
        {
            string action = lane.Actions[0];
            var box = new TextBox
            {
                Width = 88 /* "Backspace" */, FontFamily = Mono, FontSize = 12, IsReadOnly = true, IsReadOnlyCaretVisible = false, Cursor = Cursors.Hand,
                Text = _keys.GetValueOrDefault(action, ""), ToolTip = Tr("Click, then press the key. Delete clears it."),
            };
            AutomationProperties.SetName(box, Tf($"Key for {lane.Name}"));
            MarkEmpty(box, lane);
            box.PreviewKeyDown += (_, e) => CaptureKey(e, lane, box);
            var strip = new Border { Width = 3, Background = LaneColor(action), Margin = new Thickness(0, 3, 8, 3) };
            var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { T(lane.Name, 13, bold: true) } };
            // The pads that usually feed the lane: what to expect before any pad is linked.
            string pads = string.Join(", ", Layouts.Pieces(lane).Select(p => Tr(DrumKit.GeneralMidiPads[(int)p].Name)));
            if (pads != "" && pads != lane.Name) name.Children.Add(T(pads, 11, Muted));
            var cell = new DockPanel { Height = 38, Margin = new Thickness(0, 0, 14, 0), Children = { Docked(strip, Dock.Left), Docked(box, Dock.Right), name } };
            if (!lane.Optional) { _keyGrid.Children.Add(cell); continue; }
            cell.Width = 656.0 / 3 - 14; // the grid's first column
            _optionalKeys.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { cell, T(Tr("Optional. Give it a pad later in Mapping."), 12, Muted) } });
        }
    }

    private static void MarkEmpty(TextBox box, Lane lane) { if (box.Text == "" && !lane.Optional) box.BorderBrush = Warn; else box.ClearValue(BorderBrushProperty); }

    /// <summary>The key box takes the next key pressed: its name as profiles write it. Tab moves on, Esc leaves,
    /// Delete clears; keys a game can't use (Shift, Ctrl...) are ignored.</summary>
    private void CaptureKey(KeyEventArgs e, Lane lane, TextBox box)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Tab) return;
        e.Handled = true;
        if (key == Key.Escape) { Keyboard.ClearFocus(); return; }
        string? name = key == Key.Delete ? "" : Setup.KeyName(KeyInterop.VirtualKeyFromKey(key));
        if (name is null) return;
        try { if (name != "") KeyNames.Parse(name); }
        catch (InvalidDataException) { return; } // no scan code on this keyboard layout
        _keys[lane.Actions[0]] = name;
        box.Text = name;
        MarkEmpty(box, lane);
        ShowKeysState();
    }

    private void Create()
    {
        string name = _profileName.Text.Trim();
        if (BadName(name) is { } bad) { _gameError.Show(bad, _profileName); return; }
        if (File.Exists(System.IO.Path.Combine(ProfilesDir, name + ".json")))
        {
            _gameError.Show(Tf($"A profile named \"{name}\" already exists."), _profileName, Setup.FreeName(ProfilesDir, name));
            return;
        }
        var profile = new Profile
        {
            Name = name, Group = _layout.Group, Layout = _layout.Id,
            Keys = _layout.Lanes.ToDictionary(l => l.Actions[0], l => _keys.GetValueOrDefault(l.Actions[0], "")),
        };
        if (_from is not null)
        {
            string path = System.IO.Path.Combine(ProfilesDir, name + ".json");
            profile.Drums = _from.Profile.Drums; // same folder as the current profile: same relative path
            profile.HoldMs = _from.HoldMs;
            try { profile.SaveAs(path); Finish(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _gameError.Show(Tf($"Profile not written: {ex.Message}")); }
            return;
        }

        string kitName = _kitName.Text.Trim();
        var kit = _yarg is null ? DrumKit.CreateEmpty(kitName) : DrumKit.FromYargBinds(_yarg, _yargPath!, null, null);
        kit.Device = _device;
        kit.Channel = _channel.SelectedIndex <= 0 ? null : _channel.SelectedIndex;
        Exception? last = null;
        foreach (var root in AppPaths.Roots)
        {
            try
            {
                string path = Setup.Create(root, kit, kitName, profile, name);
                Finish(path, created: true, note: root == AppPaths.Roots[0] ? null : Tr("Documents couldn't be used, so your files are kept in the app's own folder."));
                return;
            }
            catch (InvalidOperationException ex) { _gameError.Show(ex.Message); return; } // a name taken in the fallback folder
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { last = ex; }
        }
        _gameError.Show(AppPaths.Portable is null
            ? Tr("Couldn't save your setup. Nothing was changed. Close apps that may be using your Documents folder and try again.")
            : Tr("Couldn't save your setup. Nothing was changed. Move the MIDI Drum Mapper folder somewhere you can save files, like Desktop, and try again."));
        _create.ToolTip = last!.Message; // details for support, kept out of the message
        _create.Content = Tr("Try again");
    }
}
