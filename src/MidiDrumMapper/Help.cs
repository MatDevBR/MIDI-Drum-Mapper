using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace MidiDrumMapper;

/// <summary>
/// Contextual help: a small "i" beside a technical setting, with what it does, when to change it and the side effect.
/// The texts describe the code (DrumProcessor, KeyScheduler): change them together.
/// </summary>
static class Help
{
    public static string Hold => Tr("How long each key stays pressed after a hit, in ms. It does not delay the hit.\n\n"
            + "Increase it if the game misses hits (one frame is about 17 ms at 60 FPS). Too high, and fast hits on the same key merge into one.");
    public static string MinVelocity => Tr("Minimum hit intensity that counts (1-127).\n\n"
            + "Increase it if a pad triggers on light hits or when you hit the pad next to it. Decrease it to register softer hits. Too low lets vibration through; too high loses soft hits.");
    public static string Debounce => Tr("Ignores repeats of the same note within this time, in ms.\n\n"
            + "Increase it if one hit counts twice. Too high, and fast rolls lose hits: 25 ms allows up to 40 hits per second, 200 ms only 5.");
    public static string Channel => Tr("The MIDI channel your kit sends on, usually 10. Hits on other channels are ignored. Not sure? Pick \"All channels\".");
    public static string Rejections => Tr("Hits that sent no key.\n\nToo weak: under Min velocity.\nDebounce: repeated too soon.\n"
            + "Lane gate: another note just hit the same lane.\nNo release: the kit did not end the previous hit.");
    public static string Integrity => Tr("Send failures: Windows refused a key.\nKey conflicts: a hit came while its key was still down, so the game may see one press. Lower Hold.\n"
            + "Not mapped: the note has no lane, or its lane has no key.\n"
            + "Keys down / up: keys pressed and released. They should match.");

    /// <summary>A tooltip that wraps: a plain string would be one long line.</summary>
    public static ToolTip Tip(string text) => new() { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 300 }, Padding = new Thickness(10, 7, 10, 8) };

    /// <summary>The icon. Its tooltip opens on hover and on Tab (WPF does both) and on a click, which WPF alone would
    /// only close; Esc, leaving it or losing the focus closes it. Top: beside a table, so the values stay in sight.</summary>
    public static Button Icon(string about, string text, PlacementMode side = PlacementMode.Bottom)
    {
        var tip = Tip(text);
        var b = new Button { ToolTip = tip, Margin = new Thickness(2, -3, 0, -3), VerticalAlignment = VerticalAlignment.Center };
        b.SetResourceReference(FrameworkElement.StyleProperty, "Help");
        ToolTipService.SetInitialShowDelay(b, 200);
        ToolTipService.SetPlacement(b, side);
        AutomationProperties.SetName(b, Tf($"About {about}"));
        AutomationProperties.SetHelpText(b, text);
        b.Click += (_, _) => { tip.PlacementTarget = b; tip.Placement = side; tip.IsOpen = true; };
        b.MouseLeave += (_, _) => tip.IsOpen = false;
        b.LostKeyboardFocus += (_, _) => tip.IsOpen = false;
        b.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && tip.IsOpen) { tip.IsOpen = false; e.Handled = true; } };
        return b;
    }
}
