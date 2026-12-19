using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MidiDrumMapper;

/// <summary>Colours and small control factories shared by the window and its pages (code-only WPF).</summary>
static partial class Theme
{
    public static readonly Brush Bg = Hex("#0A1421"), Card = Hex("#0E1D2E"), Header = Hex("#123A63"), Edge = Hex("#1B3350"),
        Accent = Hex("#35C6F4"), Fg = Brushes.White, Dim = Hex("#8FA3B8"), Good = Hex("#2ECC71"), Bad = Hex("#E74C3C"),
        Off = Hex("#7A1F1F"), Gold = Hex("#C9A227");

    public static readonly FontFamily Mono = new("Consolas");

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex CamelSplit();

    /// <summary>FiveLaneRedDrum → 5-LANE RED DRUM.</summary>
    public static string Friendly(string action) =>
        CamelSplit().Replace(action, " ").Replace("Five Lane", "5-Lane").Replace("Four Lane", "4-Lane").ToUpperInvariant();

    public static Brush LaneColor(string action) =>
        action.Contains("Red") ? Hex("#E53935") : action.Contains("Yellow") ? Hex("#FDD835") : action.Contains("Blue") ? Hex("#1E88E5")
        : action.Contains("Orange") ? Hex("#FB8C00") : action.Contains("Green") ? Hex("#43A047") : action == "Kick" ? Hex("#8E24AA") : Dim;

    // Frozen: the static brushes are shared by windows on different threads (one window per profile).
    public static SolidColorBrush Hex(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    public static TextBlock T(string text, double size, Brush? color = null, bool bold = false) =>
        new() { Text = text, FontSize = size, Foreground = color ?? Fg, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };

    public static Button Btn(string text, RoutedEventHandler click, double width, Brush? bg = null)
    {
        var b = new Button { Content = text, MinWidth = width, Height = 30, Padding = new Thickness(8, 0, 8, 0), FontSize = 13, Foreground = Fg, Background = bg ?? Header, BorderBrush = Accent, Cursor = Cursors.Hand };
        b.Click += click;
        return b;
    }

    public static ComboBox Combo(double width) =>
        new() { Width = width, Height = 28, FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center };

    public static T2 Pad<T2>(T2 e, double left = 0, double top = 0, double right = 8, double bottom = 0) where T2 : FrameworkElement
    {
        e.Margin = new Thickness(left, top, right, bottom);
        return e;
    }
}
