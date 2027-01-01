using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using DS4Windows;
using DS4WinWPF.Translations;

namespace DS4WinWPF.DS4Forms;

internal static class MacroTimingWarnings
{
    // About one frame at 60 Hz. Requested waits are a hint, not a minimum
    // duration enforced by the player or a measurement of game input.
    private const int ShortPressMilliseconds = 17;

    internal static string Describe(IEnumerable<int> macro, bool keepKeyState)
    {
        // Replay toggles from the saved codes. After a step is deleted the
        // recorder's original down/up icons can be stale.
        var held = new Dictionary<int, (int Step, long Time)>();
        long elapsed = 0;
        int step = 0;
        string shortPress = null;
        foreach (int code in macro)
        {
            step++;
            if (code is >= MacroStep.WAIT_OFFSET and < 1_000_000)
            {
                elapsed += code - MacroStep.WAIT_OFFSET;
                continue;
            }

            // Ignore touch start/end markers, rumble, lightbar and unknown codes.
            if (code is < 1 or > 286) continue;
            if (!held.Remove(code, out var press))
            {
                held.Add(code, (step, elapsed));
                continue;
            }

            long wait = elapsed - press.Time;
            if (shortPress == null && SpecialAction.IsDigitalMacroButton(code) && wait < ShortPressMilliseconds)
                shortPress = string.Format(Strings.ResourceManager.GetString("RecordBox.ShortPress"),
                    press.Step, MacroParser.macroInputNames[code], wait);
        }

        if (keepKeyState || held.Count == 0) return shortPress ?? string.Empty;
        var missing = held.MinBy(item => item.Value.Step);
        string name = missing.Key <= 255 ? KeyInterop.KeyFromVirtualKey(missing.Key).ToString() :
            MacroParser.macroInputNames[missing.Key];
        string release = string.Format(Strings.ResourceManager.GetString("RecordBox.MissingRelease"),
            missing.Value.Step, name);
        return shortPress == null ? release : shortPress + Environment.NewLine + release;
    }
}
