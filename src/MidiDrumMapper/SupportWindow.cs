using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using static MidiDrumMapper.Theme;
using Path = System.Windows.Shapes.Path;

namespace MidiDrumMapper;

/// <summary>
/// Voluntary contributions: opened only by its button, unlocks nothing, no network access (the browser opens the page).
/// One block per method: another one goes below, after a Divider line.
/// </summary>
sealed class SupportWindow : Window
{
    private static string EntryText => Tr("Support Project");
    private static string EntryTip => Tr("The app is free. Contributions are optional.");
    private static string Heading => Tr("Enjoying MIDI Drum Mapper?");
    private static string Message => Tr("MIDI Drum Mapper is free, with every feature included. If you like it, a voluntary contribution helps keep its development going.");
    private static string Method => Tr("GITHUB SPONSORS");
    private static string HowTo => Tr("Scan the code with your phone, or open the page in your browser. You need a GitHub account.");
    private static string OpenPage => Tr("Sponsor on GitHub");
    private static string OpenFailed => Tr("Couldn't open the browser. Copy the link above.");
    private static string Thanks => Tr("Thank you for using the app, with or without a contribution.");
    private static string CloseText => Tr("Close");

    private const string Url = "https://github.com/sponsors/MatDevBR";

    /// <summary>Url as a QR code (version 3, level M): 29 modules plus the 4-module margin, one stroke per run. Change both together.</summary>
    private const string Qr = "M4 4.5h7m2 0h2m2 0h2m1 0h4m2 0h7M4 5.5h1m5 0h1m1 0h3m3 0h2m2 0h3m1 0h1m5 0h1M4 6.5h1m1 0h3m1 0h1m2 0h8m1 0h2m2 0h1m1 0h3m1 0h1M4 7.5h1m1 0h3m1 0h1m3 0h2m1 0h4m1 0h1m3 0h1m1 0h3m1 0h1M4 8.5h1m1 0h3m1 0h1m1 0h1m2 0h1m2 0h1m4 0h1m2 0h1m1 0h3m1 0h1M4 9.5h1m5 0h1m2 0h3m1 0h1m1 0h1m3 0h1m2 0h1m5 0h1M4 10.5h7m1 0h1m1 0h1m1 0h1m1 0h1m1 0h1m1 0h1m1 0h1m1 0h7M13 11.5h1m1 0h4m2 0h3M4 12.5h1m1 0h1m1 0h1m1 0h1m2 0h1m4 0h1m1 0h2m6 0h1m2 0h1M6 13.5h1m1 0h2m1 0h3m4 0h3m3 0h1m1 0h1m2 0h1m2 0h1M6 14.5h2m2 0h1m1 0h1m1 0h1m2 0h1m2 0h2m3 0h2m1 0h1m1 0h3M4 15.5h3m2 0h1m1 0h1m1 0h1m1 0h1m4 0h3m4 0h2m2 0h1M4 16.5h1m2 0h1m2 0h4m7 0h1m3 0h2m2 0h1m1 0h2M4 17.5h1m1 0h3m2 0h2m4 0h1m2 0h3m1 0h3m2 0h1m2 0h1M4 18.5h1m3 0h1m1 0h2m1 0h1m2 0h1m1 0h1m2 0h2m3 0h1m1 0h2m1 0h2M6 19.5h1m1 0h1m2 0h2m1 0h1m2 0h5m2 0h3m2 0h1m1 0h1M4 20.5h1m4 0h2m2 0h1m1 0h1m2 0h1m1 0h2m1 0h2m1 0h2m1 0h1m1 0h2M6 21.5h2m1 0h1m1 0h2m2 0h1m2 0h1m1 0h3m2 0h2m2 0h2m1 0h1M4 22.5h1m3 0h3m3 0h4m2 0h3m2 0h1m1 0h2m2 0h2M5 23.5h4m2 0h1m1 0h1m2 0h1m2 0h11m1 0h1M4 24.5h1m1 0h1m1 0h4m2 0h1m1 0h1m3 0h9M12 25.5h1m1 0h4m1 0h2m2 0h2m3 0h1m1 0h3M4 26.5h7m4 0h2m1 0h1m1 0h2m1 0h2m1 0h1m1 0h2m1 0h2M4 27.5h1m5 0h1m2 0h1m1 0h1m1 0h6m1 0h1m3 0h2m1 0h1M4 28.5h1m1 0h3m1 0h1m1 0h3m1 0h1m1 0h1m5 0h5m2 0h2M4 29.5h1m1 0h3m1 0h1m2 0h2m1 0h3m1 0h1m3 0h1m2 0h2m1 0h3M4 30.5h1m1 0h3m1 0h1m1 0h2m1 0h2m6 0h1m3 0h3m2 0h1M4 31.5h1m5 0h1m4 0h3m1 0h1m1 0h5m2 0h1m2 0h1M4 32.5h7m1 0h1m4 0h2m1 0h2m1 0h3m1 0h2m2 0h2";
    private const int QrModules = 37;

    private readonly TextBox _link = new() { Text = Url, IsReadOnly = true, FontFamily = Mono, FontSize = 12, Height = 28 };
    private readonly TextBlock _error = new() { FontSize = 12, Foreground = Bad, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };

    /// <summary>The entry in the tab bar: quieter than the tabs, never red (red means error or recording).</summary>
    public static Button Entry(Action open)
    {
        var heart = new Path
        {
            Data = Geometry.Parse("M6,10.6 L1.6,6.1 A2.75,2.75 0 0 1 6,2.9 A2.75,2.75 0 0 1 10.4,6.1 Z"), Width = 12, Height = 12, StrokeThickness = 1.2, StrokeLineJoin = PenLineJoin.Round,
            Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
        };
        var b = Btn("", (_, _) => open(), 0, variant: "Ghost");
        heart.SetBinding(Shape.StrokeProperty, new Binding(nameof(Foreground)) { Source = b });
        b.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { heart, new TextBlock { Text = EntryText, FontSize = 12, VerticalAlignment = VerticalAlignment.Center } } };
        b.Height = 26;
        b.Margin = new Thickness(0, 0, 4, 0);
        b.ToolTip = EntryTip;
        AutomationProperties.SetName(b, EntryText);
        return b;
    }

    public SupportWindow(Window owner)
    {
        Title = EntryText;
        Owner = owner;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        UseLayoutRounding = true;
        Resources = CreateResources();
        UseDarkTitleBar(this);
        Background = Bg;
        Foreground = Fg;
        FontFamily = Ui;
        FontSize = 13;

        var qr = new Path { Data = Geometry.Parse(Qr), Stroke = Bg, StrokeThickness = 1, Width = QrModules, Height = QrModules };
        RenderOptions.SetEdgeMode(qr, EdgeMode.Aliased);
        qr.LayoutTransform = new ScaleTransform(4, 4); // 4 px per module: whole pixels at 125, 150 and 175% too
        var tile = new Border { Background = Fg, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 20, 0), Child = qr };
        AutomationProperties.SetName(_link, Tr("GitHub Sponsors link"));

        var open = Btn(OpenPage, (_, _) => Open(Url), 0);
        var action = new DockPanel { Height = 34, Margin = new Thickness(0, 8, 0, 0), Children = { open, _error } };
        AutomationProperties.SetLiveSetting(_error, AutomationLiveSetting.Polite);
        var method = new DockPanel
        {
            Margin = new Thickness(0, 18, 0, 0),
            Children = { tile, new StackPanel { Children = { T(Method, 11, Muted, bold: true), Wrapped(HowTo, 4, 10), _link, action } } },
        };

        // No default button: with the output on, a pad sends real keys to this window. Close answers Esc only.
        var close = Btn(CloseText, (_, _) => Close(), 72);
        close.IsCancel = true;
        close.Height = 32;
        DockPanel.SetDock(close, Dock.Right);
        var footer = new Border
        {
            Background = Surface1, BorderBrush = Divider, BorderThickness = new Thickness(0, 1, 0, 0), Height = 56, Padding = new Thickness(20, 0, 16, 0),
            Child = new DockPanel { Children = { close, T(Thanks, 12, Fg2) } },
        };
        Content = new StackPanel
        {
            Width = 520, Background = Bg,
            Children = { new StackPanel { Margin = new Thickness(20, 18, 20, 20), Children = { T(Heading, 16, bold: true), Wrapped(Message, 4, 0), method } }, footer },
        };
        // The link, not a button: the kick is usually Space, which would press a focused button.
        Loaded += (_, _) => _link.Focus();
    }

    private static TextBlock Wrapped(string text, double top, double bottom) =>
        new() { Text = text, Foreground = Fg2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top, 0, bottom) };

    private void Open(string url)
    {
        _error.Text = "";
        _link.Focus();
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); }
        catch (Win32Exception)
        {
            _error.Text = OpenFailed;
            UIElementAutomationPeer.CreatePeerForElement(_error)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            _link.SelectAll();
        }
    }
}
