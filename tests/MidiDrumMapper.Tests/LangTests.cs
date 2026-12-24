using System.Text;
using System.Text.RegularExpressions;
using MidiDrumMapper.Core;
using Xunit;

namespace MidiDrumMapper.Tests;

/// <summary>Never calls Lang.Set: it is static, and the other tests read English texts in parallel.</summary>
public partial class LangTests
{
    [Theory]
    // chosen in the menu, installer's language then, installer's language now, Windows
    [InlineData(null, null, null, "pt-BR", "pt-BR")] // portable, first time: Windows
    [InlineData(null, null, null, "pt-PT", "pt-BR")]
    [InlineData(null, null, null, "de-DE", "en")]
    [InlineData(null, null, "en", "pt-BR", "en")] // installed: the installer's choice, whatever Windows has
    [InlineData(null, null, "pt-BR", "en-US", "pt-BR")]
    [InlineData("pt-BR", null, null, "en-US", "pt-BR")] // the menu, portable
    [InlineData("pt-BR", "en", "en", "en-US", "pt-BR")] // the menu, installed; an update in the same language keeps it
    [InlineData("en", "en", "pt-BR", "pt-BR", "pt-BR")] // installed again in another language: that one
    [InlineData("xx", "xx", "xx", "pt-BR", "pt-BR")] // edited by hand: ignored
    public void PicksTheLanguage(string? chosen, string? over, string? installed, string windows, string expected) =>
        Assert.Equal(expected, Lang.Pick(chosen, over, installed, windows));

    [Fact]
    public void EveryTextInTheCodeHasAPortugueseText()
    {
        var keys = Directory.GetFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)).SelectMany(f => Keys(File.ReadAllText(f))).ToHashSet();
        Assert.True(keys.Count > 400, $"only {keys.Count} texts found: did the reader below break?");
        Assert.Empty(keys.Where(k => !Portuguese.Texts.ContainsKey(k)));
    }

    [Fact]
    public void PadNamesHaveAPortugueseText() =>
        Assert.Empty(DrumKit.GeneralMidiPads.Select(p => p.Name).Where(n => !Portuguese.Texts.ContainsKey(n)));

    [Fact]
    public void TranslationsKeepEveryValueAndTheSpacesAround()
    {
        static string Values(string s) => string.Join(' ', Value().Matches(s).Select(m => m.Value).Order());
        static (int, int) Spaces(string s) => (s.Length - s.TrimStart(' ').Length, s.Length - s.TrimEnd(' ').Length);
        Assert.Empty(Portuguese.Texts.Where(t => t.Value.Trim() == "" || Values(t.Key) != Values(t.Value) || Spaces(t.Key) != Spaces(t.Value)).Select(t => t.Key));
    }

    [Fact]
    public void TheReaderSeesFormatsConcatenationAndNestedTexts() =>
        Assert.Equal(["a {0:000} b {1}", "n\n1", "x"], Keys("""Tf($"a {n:000} b {(c ? Tr("x") : "y")}"); Tr("n\n" + "1")""").Order());

    [GeneratedRegex(@"\{\d+[^}]*\}")]
    private static partial Regex Value();

    [GeneratedRegex(@"\b(?:T[rf]\((?:Grouping, )?|Is\(line, )(?=\$?"")")]
    private static partial Regex Call();

    [GeneratedRegex(@"\G\s*\+\s*(?=\$?"")")]
    private static partial Regex Plus();

    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(d!.FullName, "MidiDrumMapper.sln"))) d = d.Parent;
        return d.FullName;
    }

    /// <summary>The keys of the Tr("..."), Tf($"...") and Is(line, "...") calls, as the compiler makes them.</summary>
    private static IEnumerable<string> Keys(string code)
    {
        foreach (Match call in Call().Matches(code))
        {
            var key = new StringBuilder();
            int i = call.Index + call.Length, value = 0;
            while (true)
            {
                i = Literal(code, i, key, ref value);
                if (Plus().Match(code, i) is not { Success: true } plus) break;
                i += plus.Length;
            }
            yield return key.ToString();
        }
    }

    /// <summary>Appends the literal at i; returns the index after it.</summary>
    private static int Literal(string code, int i, StringBuilder key, ref int value)
    {
        bool interpolated = code[i] == '$';
        if (interpolated) i++;
        for (i++; code[i] != '"'; i++)
        {
            if (code[i] == '\\') { key.Append(code[++i] == 'n' ? '\n' : code[i]); continue; }
            if (!interpolated || code[i] != '{') { key.Append(code[i]); continue; }
            int depth = 0, format = -1;
            for (i++; depth > 0 || code[i] != '}'; i++)
            {
                if (code[i] == '"') { int ignored = 0; i = Literal(code, i - (code[i - 1] == '$' ? 1 : 0), new StringBuilder(), ref ignored) - 1; }
                else if (code[i] is '(' or '[' or '{') depth++;
                else if (code[i] is ')' or ']' or '}') depth--;
                else if (code[i] == ':' && depth == 0) format = i;
            }
            key.Append('{').Append(value++).Append(format < 0 ? "" : code[format..i]).Append('}');
        }
        return i + 1;
    }
}
