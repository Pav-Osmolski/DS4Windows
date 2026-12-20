using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Input;
using DS4Windows;
using DS4Windows.DS4Control;
using DS4WinWPF.Translations;

namespace DS4WinWPF.DS4Forms;

// Display names never participate in equality. In particular, a macro, a key
// and a shift trigger on the same physical button remain separate settings.
internal sealed record ProfileComparisonRow(string Key, string Section, string Label,
    string Left, string Right, bool Changed)
{
    private static readonly Regex WordBreak = new(
        @"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", RegexOptions.CultureInvariant);

    internal static ProfileComparisonRow Create(ProfileDifference difference)
    {
        var parts = difference.Key.Split('/');
        string root = parts[0];
        string section = Group(root);
        string label = string.Join(" · ", parts.Skip(root is "Control" or "ProfileActionNames" ? 1 : 0)
            .Select(part => LabelFor(part.TrimStart('@'))));
        return new(difference.Key, section, label, Display(parts, difference.Left),
            Display(parts, difference.Right), difference.Changed);
    }

    private static string LabelFor(string part)
    {
        string prefix = part.Length > 2 ? part[..2] : "";
        if (prefix is "LS" or "RS" or "L2" or "R2")
        {
            string stick = prefix switch
            {
                "LS" => UiText.Get("Left stick"),
                "RS" => UiText.Get("Right stick"),
                _ => prefix
            };
            return stick + " · " + LabelFor(part[2..]);
        }

        string resource = part switch
        {
            "OutputContDevice" => "EmulatedController",
            "Ds3MotionSmoothingMs" => "Ds3MotionSmoothing",
            _ => part
        };
        // Many profile fields share a resource key with the editor. Split
        // remaining field names into words instead of exposing XML markup.
        string translated = Strings.ResourceManager.GetString(resource);
        if (!string.IsNullOrEmpty(translated) && translated.Length <= 54 && !translated.Contains('{'))
            return translated;
        string words = WordBreak.Replace(part, " ");
        return char.ToUpperInvariant(words[0]) + words[1..];
    }

    private static string Display(string[] parts, string value)
    {
        if (value == null) return "—";
        if (parts is ["Control" or "ShiftControl", "Key", _] && byte.TryParse(value, out byte code))
        {
            var key = KeyInterop.KeyFromVirtualKey(code);
            if (key != System.Windows.Input.Key.None) return $"{key} ({code})";
        }
        if (parts[0] == "OutputContDevice" && Enum.TryParse<OutContType>(value, out var output))
            return OutContTypeCompatibility.ToDisplayName(output);
        if (parts[0] == "Ds3MotionSmoothingMs") return value + " ms";
        if (parts[0] is "ProfileActionNames" or "DualSenseMuteOnProfileName" or "DualSenseMuteOffProfileName")
            return value;
        return value switch
        {
            "true" => UiText.Get("On"),
            "false" => UiText.Get("Off"),
            _ => value
        };
    }

    private static string Group(string name)
    {
        bool Starts(params string[] prefixes) =>
            prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        if (Starts("Control", "ShiftControl", "ButtonDebounce", "Debouncing")) return Strings.Controls;
        if (name == "ProfileActionNames") return UiText.Get("Special Actions");
        if (Starts("Switch2")) return "Nintendo Switch 2";
        if (Starts("AudioHaptics")) return UiText.Get("Audio Haptics");
        if (Starts("TriggerLab")) return UiText.Get("Trigger Lab");
        if (Starts("Gyro", "SA", "DualSenseGyro", "UseDs3", "Ds3Motion", "Ds3Adaptive")) return Strings.Gyro;
        if (Starts("Touch", "StartTouch", "Tap", "DoubleTap", "Scroll", "Trackball")) return Strings.Touchpad;
        if (Starts("LS", "RS", "L2", "R2", "SX", "SZ", "LeftStick", "RightStick",
            "LeftTrigger", "RightTrigger", "DS3Pressure", "Square", "Sensitivity")) return Strings.AxisConfig;
        if (Starts("Lightbar", "Led", "Rainbow", "MaxSat", "Flash", "Charging", "PlayerIndicators")
            || name.EndsWith("Color", StringComparison.Ordinal)) return Strings.Lightbar;
        if (Starts("Rumble", "InverseRumble")) return Strings.Rumble;
        if (Starts("Output", "Dinput", "GenericJoystick", "DS4Output")) return UiText.Get("Output");
        return UiText.Get("Advanced");
    }

    internal bool Matches(string text) =>
        new[] { Key, Section, Label, Left, Right }.Any(value =>
            value.Contains(text, StringComparison.CurrentCultureIgnoreCase));

    internal static string Report(string left, string right, IEnumerable<ProfileComparisonRow> rows)
    {
        var report = new StringBuilder().AppendLine($"{left}  →  {right}");
        foreach (var group in rows.Where(row => row.Changed).GroupBy(row => row.Section))
        {
            report.AppendLine().AppendLine(group.Key);
            foreach (var row in group)
                report.AppendLine($"• {row.Label}   {row.Left}  →  {row.Right}");
        }
        return report.ToString();
    }
}
