using System.Globalization;

namespace MidiDrumMapper.Core;

/// <summary>
/// The language of the window. The English text stays in the code and is the key of the Portuguese table
/// (<see cref="Portuguese"/>); a text missing there shows in English. Set once, before the first window: lane names and
/// other static texts are read when first used. The terminal and the session CSV never set it, so they stay in English.
/// </summary>
public static class Lang
{
    public const string English = "en", Brazilian = "pt-BR";

    public static string Current { get; private set; } = English;

    /// <summary>For counters with thousands: 1,234 in English, 1.234 in Portuguese.</summary>
    public static CultureInfo Grouping { get; private set; } = CultureInfo.InvariantCulture;

    public static void Set(string language)
    {
        Current = language;
        Grouping = language == Brazilian ? CultureInfo.GetCultureInfo(Brazilian) : CultureInfo.InvariantCulture;
    }

    public static string Tr(string text) => Current == Brazilian && Portuguese.Texts.TryGetValue(text, out var t) ? t : text;

    /// <summary>For $"..." texts: the key has {0}, {1:000}... in place of the values, so a translation can reorder them.</summary>
    public static string Tf(FormattableString text) => Tf(CultureInfo.CurrentCulture, text);

    public static string Tf(CultureInfo numbers, FormattableString text) => string.Format(numbers, Tr(text.Format), text.GetArguments());

    /// <summary>
    /// The language to open in. chosen: picked in the app's menu, when the installer's language was chosenOver. installed:
    /// the installer's language now, null in a portable copy. The menu wins until an install in another language; with
    /// neither, Windows decides.
    /// </summary>
    public static string Pick(string? chosen, string? chosenOver, string? installed, string windows)
    {
        if (Known(chosen) && chosenOver == installed) return chosen!;
        if (Known(installed)) return installed!;
        return windows.StartsWith("pt", StringComparison.OrdinalIgnoreCase) ? Brazilian : English;

        static bool Known(string? language) => language is English or Brazilian;
    }
}
