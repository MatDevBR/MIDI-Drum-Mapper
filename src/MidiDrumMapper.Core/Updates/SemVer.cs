using System.Globalization;
using System.Text.RegularExpressions;

namespace MidiDrumMapper.Core.Updates;

/// <summary>A version as semver.org orders it: 0.9.0 &lt; 0.10.0-beta.2 &lt; 0.10.0-beta.10 &lt; 0.10.0. Build data (+abc) is ignored.</summary>
public sealed partial record SemVer(int Major, int Minor, int Patch, string Pre = "") : IComparable<SemVer>
{
    [GeneratedRegex(@"^v?(0|[1-9]\d{0,8})\.(0|[1-9]\d{0,8})\.(0|[1-9]\d{0,8})(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Form();

    /// <summary>"0.2.0", "v0.2.0" (a tag) or "0.2.0-beta.1+abc"; null for anything else.</summary>
    public static SemVer? Parse(string? text)
    {
        if (text is null || Form().Match(text) is not { Success: true } m || text.EndsWith('\n')) return null;
        int N(int group) => int.Parse(m.Groups[group].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture);
        return new(N(1), N(2), N(3), m.Groups[4].Value);
    }

    public int CompareTo(SemVer? other)
    {
        if (other is null) return 1;
        int c = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));
        if (c != 0 || Pre == other.Pre) return c;
        if (Pre == "" || other.Pre == "") return Pre == "" ? 1 : -1; // a release comes after its pre-releases
        string[] a = Pre.Split('.'), b = other.Pre.Split('.');
        for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
        {
            bool x = a[i].All(char.IsAsciiDigit), y = b[i].All(char.IsAsciiDigit);
            c = x && y ? System.Numerics.BigInteger.Parse(a[i], CultureInfo.InvariantCulture).CompareTo(System.Numerics.BigInteger.Parse(b[i], CultureInfo.InvariantCulture))
                : x != y ? (x ? -1 : 1) // numbers come before words
                : string.CompareOrdinal(a[i], b[i]);
            if (c != 0) return c;
        }
        return a.Length.CompareTo(b.Length);
    }

    public override string ToString() => $"{Major}.{Minor}.{Patch}{(Pre == "" ? "" : "-" + Pre)}";
}
