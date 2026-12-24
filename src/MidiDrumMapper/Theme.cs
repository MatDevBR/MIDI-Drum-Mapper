using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace MidiDrumMapper;

/// <summary>
/// Design tokens and small control factories shared by the window and its pages (code-only WPF).
/// Single source of the palette: Theme.Styles.cs builds the control templates from these brushes.
/// See docs/design/DESIGN_SYSTEM.md.
/// </summary>
static partial class Theme
{
    // Graphite neutrals, darkest to lightest.
    public static readonly SolidColorBrush Bg = Hex("#121315"), Surface1 = Hex("#18191C"), Surface2 = Hex("#1F2024"), Surface3 = Hex("#2A2C31"),
        Divider = Hex("#2E3036"), DividerStrong = Hex("#41444C"),
        Fg = Hex("#E6E7EA"), Fg2 = Hex("#A2A6AF"), Muted = Hex("#8A8E97"); // Muted: 5.35:1 on Surface1, 4.96:1 on Surface2 (text >= 4.5:1)

    // Colour only where it means state.
    public static readonly SolidColorBrush Accent = Hex("#4CC2E8"), Good = Hex("#3DD68C"), Bad = Hex("#F0524F"), Warn = Hex("#E8B23A"), Rec = Hex("#E5484D"),
        OutputOn = Hex("#2FB36A"), OutputOnFg = Hex("#0B1A10"), OutputOff = Hex("#2A1D1F"), OutputOffLine = Hex("#5A2A2C"), OutputOffFg = Hex("#E9A9A7"),
        Bronze = Hex("#8A7443"), WarnBg = Hex("#2E2614"); // WarnBg: notice strips (pending lanes), as the Monitor's PAUSED badge

    // Kit volume, drawn once (never per strike): derived from the neutrals and Bronze, no new hues.
    public static readonly Brush HeadFill = Vertical(Surface3, Surface2), ShellFill = Vertical(Surface2, Bg);
    public static readonly SolidColorBrush BronzeTint = Alpha(Bronze, 0.18), BronzeGroove = Alpha(Bronze, 0.35);

    private static Brush Vertical(SolidColorBrush top, SolidColorBrush bottom)
    {
        var brush = new LinearGradientBrush(top.Color, bottom.Color, 90);
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush Alpha(SolidColorBrush b, double opacity)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * opacity), b.Color.R, b.Color.G, b.Color.B));
        brush.Freeze();
        return brush;
    }

    // Alias kept for DrumKitView.
    public static readonly SolidColorBrush Dim = Fg2;

    public static readonly FontFamily Ui = new("Segoe UI Variable Text, Segoe UI"), Mono = new("Cascadia Mono, Consolas");

    /// <summary>"0".."127": MIDI values as text without allocating on every event.</summary>
    public static readonly string[] Numbers = Enumerable.Range(0, 128).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();

    // Cached: LaneColor runs on every strike.
    private static readonly SolidColorBrush LaneRed = Hex("#E53935"), LaneYellow = Hex("#FDD835"), LaneBlue = Hex("#1E88E5"),
        LaneOrange = Hex("#FB8C00"), LaneGreen = Hex("#43A047"), LaneKick = Hex("#A64BD1");

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex CamelSplit();

    /// <summary>FiveLaneRedDrum → 5-LANE RED DRUM, in the app's language.</summary>
    public static string Friendly(string action) => Tr(ActionText(action));

    /// <summary>The same in English.</summary>
    public static string ActionText(string action) =>
        CamelSplit().Replace(action, " ").Replace("Five Lane", "5-Lane").Replace("Four Lane", "4-Lane").ToUpperInvariant();

    public static Brush LaneColor(string action) =>
        action.Contains("Red") ? LaneRed : action.Contains("Yellow") ? LaneYellow : action.Contains("Blue") ? LaneBlue
        : action.Contains("Orange") ? LaneOrange : action.Contains("Green") ? LaneGreen : action == "Kick" ? LaneKick : Fg2;

    // Frozen: the static brushes are shared by windows on different threads (one window per profile).
    public static SolidColorBrush Hex(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    /// <summary>Bold means SemiBold: the type scale uses only 400 and 600.</summary>
    public static TextBlock T(string text, double size, Brush? color = null, bool bold = false) =>
        new() { Text = text, FontSize = size, Foreground = color ?? Fg, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Button with the window's implicit style; variant = a style key from Theme.Styles.cs (Primary, Ghost, Danger).</summary>
    public static Button Btn(string text, RoutedEventHandler click, double width, Brush? bg = null, string? variant = null)
    {
        var b = new Button { Content = text, MinWidth = width, Cursor = Cursors.Hand };
        if (bg is not null) b.Background = bg;
        if (variant is not null) b.SetResourceReference(FrameworkElement.StyleProperty, variant);
        b.Click += click;
        return b;
    }

    /// <summary>The look of a Ghost button at the right end of the tab bar: quieter than the tabs, a 12 px outline icon in the button's colour.</summary>
    public static void EntryFace(Button b, string icon, string text, string tip)
    {
        var path = new Path
        {
            Data = Geometry.Parse(icon), Width = 12, Height = 12, StrokeThickness = 1.2, StrokeLineJoin = PenLineJoin.Round,
            Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
        };
        path.SetBinding(Shape.StrokeProperty, new Binding(nameof(Control.Foreground)) { Source = b });
        b.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { path, new TextBlock { Text = text, FontSize = 12, VerticalAlignment = VerticalAlignment.Center } } };
        b.Height = 26;
        b.Margin = new Thickness(0, 0, 4, 0);
        b.ToolTip = tip;
        System.Windows.Automation.AutomationProperties.SetName(b, text);
    }

    public static ComboBox Combo(double width) => new() { Width = width };

    public static T2 Pad<T2>(T2 e, double left = 0, double top = 0, double right = 8, double bottom = 0) where T2 : FrameworkElement
    {
        e.Margin = new Thickness(left, top, right, bottom);
        return e;
    }
}
