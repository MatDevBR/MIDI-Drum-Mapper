using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MidiDrumMapper.Core;

public sealed record YargBindSet(string Name, int Version, IReadOnlyList<ActionBinding> Actions, IReadOnlyList<string> Warnings);

/// <summary>
/// Reads a single-set .yargbinds export (format version 4). The file is only ever opened for reading.
/// Defaults mirror YARG dev: ReusableSingleButtonBinding / ReusableButtonBinding and Minis MidiButtonControl.
/// </summary>
public static partial class YargBindsImporter
{
    public const int SupportedVersion = 4;
    /// <summary>Per-control debounce when omitted (ReusableSingleButtonBinding.DEBOUNCE_THRESHOLD_DEFAULT).</summary>
    public const long DefaultControlDebounceMs = 5;
    /// <summary>Per-action debounce when omitted (ReusableButtonBinding.DEBOUNCE_THRESHOLD_DEFAULT).</summary>
    public const long DefaultActionDebounceMs = 5;
    /// <summary>A MIDI note's own press point when PressPoint is omitted (Minis MidiButtonControl: 1f/127).</summary>
    public const float DefaultMidiPressPoint = 1f / 127;

    [GeneratedRegex(@"^note(\d{3})$", RegexOptions.IgnoreCase)]
    private static partial Regex NoteName();

    public static YargBindSet Load(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    public static YargBindSet Parse(string json)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true });
        var root = doc.RootElement;
        int version = root.TryGetProperty("Version", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : -1;
        if (version != SupportedVersion)
            throw new InvalidDataException(Tf($"Unsupported .yargbinds version {version}; only version {SupportedVersion} single-set exports are supported."));
        if (!root.TryGetProperty("Bindings", out var bindings) || bindings.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException(Tr("No \"Bindings\" object: is this a single binding-set export?"));

        var warnings = new List<string>();
        var actions = new List<ActionBinding>();
        foreach (var prop in bindings.EnumerateObject())
        {
            if (!TryClassify(prop.Name, out var name, out var group))
            {
                warnings.Add($"{prop.Name}: not a drums action, skipped.");
                continue;
            }

            long actionDebounce = DefaultActionDebounceMs;
            foreach (var (key, val) in Params(prop.Value))
            {
                if (key == "DebounceThreshold") actionDebounce = ParseLong(val, DefaultActionDebounceMs, prop.Name, key, warnings);
                else warnings.Add($"{prop.Name}: unknown parameter {key}={val}, ignored.");
            }

            var controls = new List<ControlBinding>();
            if (prop.Value.TryGetProperty("Controls", out var ctrls) && ctrls.ValueKind == JsonValueKind.Array)
                foreach (var c in ctrls.EnumerateArray())
                    if (ParseControl(prop.Name, c, warnings) is { } cb) controls.Add(cb);

            actions.Add(new ActionBinding(name, group, actionDebounce, controls));
        }

        string setName = root.TryGetProperty("Name", out var n) ? n.GetString() ?? "" : "";
        return new YargBindSet(setName, version, actions, warnings);
    }

    /// <summary>Parses a YARG float written in any culture: "0,2755905" and "0.2755905" are the same value.</summary>
    public static float ParseFloat(string s) =>
        float.Parse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);

    private static bool TryClassify(string id, out string name, out DrumGroup? group)
    {
        group = null;
        name = id;
        if (id == "Drums.Kick") { name = "Kick"; return true; }
        const string elite = "EliteDrums.";
        if (!id.StartsWith(elite, StringComparison.Ordinal)) return false;
        name = id[elite.Length..];
        group = name.StartsWith("FourLane", StringComparison.Ordinal) ? DrumGroup.FourLane
              : name.StartsWith("FiveLane", StringComparison.Ordinal) ? DrumGroup.FiveLane
              : DrumGroup.Elite;
        return true;
    }

    private static ControlBinding? ParseControl(string action, JsonElement c, List<string> warnings)
    {
        string layout = c.TryGetProperty("SourceLayout", out var l) ? l.GetString() ?? "" : "";
        string control = c.TryGetProperty("ControlName", out var cn) ? cn.GetString() ?? "" : "";
        if (layout != "MidiDevice")
        {
            warnings.Add($"{action}: control {control} on {layout} is not a MIDI device, skipped.");
            return null;
        }
        var m = NoteName().Match(control);
        int note = m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : -1;
        if (note is < 0 or > 127)
        {
            warnings.Add($"{action}: MIDI control {control} is not supported yet (notes only), skipped.");
            return null;
        }

        float pressPoint = DefaultMidiPressPoint;
        string? pressText = null;
        long debounce = DefaultControlDebounceMs;
        var mode = DebounceMode.Press;
        foreach (var (key, val) in Params(c))
        {
            switch (key)
            {
                case "PressPoint":
                    try { pressPoint = ParseFloat(val); pressText = val; }
                    catch (FormatException) { warnings.Add($"{action}/{control}: PressPoint '{val}' unreadable, default 1/127 used."); }
                    break;
                case "DebounceThreshold":
                    debounce = ParseLong(val, DefaultControlDebounceMs, $"{action}/{control}", key, warnings);
                    break;
                case "DebounceMode":
                    if (!Enum.TryParse(val, out mode)) { mode = DebounceMode.Press; warnings.Add($"{action}/{control}: DebounceMode '{val}' unknown, Press used."); }
                    break;
                case "Inverted":
                    if (bool.TryParse(val, out var inv) && inv) warnings.Add($"{action}/{control}: Inverted=true is meaningless for a MIDI note, ignored.");
                    break;
                default:
                    warnings.Add($"{action}/{control}: unknown parameter {key}={val}, ignored.");
                    break;
            }
        }
        int minVelocity = Velocity.MinVelocity(pressPoint);
        if (minVelocity is < 1 or > 127)
        {
            warnings.Add($"{action}/{control}: PressPoint {pressText} gives velocity {minVelocity}, clamped to 1-127.");
            minVelocity = Math.Clamp(minVelocity, 1, 127);
        }
        return new ControlBinding(note, minVelocity, pressText, debounce, mode);
    }

    private static IEnumerable<(string Key, string Val)> Params(JsonElement owner)
    {
        if (!owner.TryGetProperty("Parameters", out var p) || p.ValueKind != JsonValueKind.Object) yield break;
        foreach (var kv in p.EnumerateObject())
            yield return (kv.Name, kv.Value.ValueKind == JsonValueKind.String ? kv.Value.GetString()! : kv.Value.GetRawText());
    }

    private static long ParseLong(string val, long fallback, string where, string key, List<string> warnings)
    {
        if (long.TryParse(val.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var r)) return r;
        warnings.Add($"{where}: {key} '{val}' unreadable, default {fallback} used.");
        return fallback;
    }
}
