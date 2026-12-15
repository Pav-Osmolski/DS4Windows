using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Input;

namespace DS4Windows;

internal static class KeyboardSpecialActionKeys
{
    internal const int VirtualKeyLimit = 255;
    private const string FunctionPrefix = "Keyboard F";
    private const string VirtualKeyPrefix = "Keyboard VK_";
    private const int FirstFunctionKey = 0x70;
    private const int LastFunctionKey = 0x87;
    private const uint VirtualKeyToCharacter = 2;

    internal sealed record Entry(int VirtualKey, Key Key, string Group)
    {
        internal string Label => Group == "Punctuation" ? PunctuationLabel(VirtualKey, Key) : LabelFor(Key);

        internal string Tag => VirtualKey is >= FirstFunctionKey and <= LastFunctionKey
            ? FunctionPrefix + (VirtualKey - FirstFunctionKey + 1).ToString(CultureInfo.InvariantCulture)
            : VirtualKeyPrefix + VirtualKey.ToString("X2", CultureInfo.InvariantCulture);
    }

    internal static IReadOnlyList<Entry> Entries { get; } = Enum.GetValues<Key>()
        .Distinct()
        .Select(key => (Key: key, VirtualKey: KeyInterop.VirtualKeyFromKey(key)))
        .Where(pair => pair.VirtualKey > 0 && pair.VirtualKey < VirtualKeyLimit &&
            pair.Key is not Key.ImeProcessed and not Key.DeadCharProcessed and not Key.System and not Key.None)
        .DistinctBy(pair => pair.VirtualKey)
        .Select(pair => new Entry(pair.VirtualKey, pair.Key, GroupFor(pair.Key)))
        .ToArray();

    private static readonly Dictionary<string, int> virtualKeys = Entries
        .ToDictionary(entry => entry.Tag, entry => entry.VirtualKey, StringComparer.Ordinal);

    internal static bool TryGetVirtualKey(string tag, out int key) => virtualKeys.TryGetValue(tag, out key);

    private static string GroupFor(Key key) => key switch
    {
        >= Key.A and <= Key.Z => "Letters",
        >= Key.D0 and <= Key.D9 => "Number row",
        >= Key.NumPad0 and <= Key.Divide or Key.NumLock => "Numpad",
        >= Key.F1 and <= Key.F24 => "Function keys",
        >= Key.LeftShift and <= Key.RightAlt or Key.LWin or Key.RWin => "Modifiers",
        >= Key.BrowserBack and <= Key.LaunchApplication2 => "Media and browser",
        >= Key.Oem1 and <= Key.Oem3 or >= Key.Oem4 and <= Key.Oem8 or Key.Oem102 => "Punctuation",
        Key.Back or Key.Tab or Key.Enter or Key.Space or Key.Escape or Key.Insert or Key.Delete or
        Key.Home or Key.End or Key.PageUp or Key.PageDown or Key.Left or Key.Right or Key.Up or Key.Down or
        Key.Apps or Key.CapsLock or Key.Scroll or Key.Pause or Key.PrintScreen => "Navigation and editing",
        _ => "Other keys",
    };

    private static string PunctuationLabel(int virtualKey, Key key)
    {
        char character = (char)MapVirtualKey((uint)virtualKey, VirtualKeyToCharacter);
        return char.IsControl(character) || char.IsWhiteSpace(character) ? LabelFor(key) : character.ToString();
    }

    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    private static extern uint MapVirtualKey(uint key, uint mapType);

    private static string LabelFor(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((int)(key - Key.D0)).ToString(CultureInfo.InvariantCulture),
        >= Key.NumPad0 and <= Key.NumPad9 => (key - Key.NumPad0).ToString(CultureInfo.InvariantCulture),
        Key.Back => "Backspace",
        Key.Enter => "Enter",
        Key.CapsLock => "Caps Lock",
        Key.Scroll => "Scroll Lock",
        Key.PrintScreen => "Print Screen",
        Key.Apps => "Menu",
        Key.LWin => "Left Windows",
        Key.RWin => "Right Windows",
        Key.Multiply => "*",
        Key.Add => "+",
        Key.Subtract => "-",
        Key.Decimal => "Decimal",
        Key.Divide => "/",
        Key.Oem1 => ";",
        Key.OemPlus => "=",
        Key.OemComma => ",",
        Key.OemMinus => "-",
        Key.OemPeriod => ".",
        Key.Oem2 => "/",
        Key.Oem3 => "`",
        Key.Oem4 => "[",
        Key.Oem5 => "\\",
        Key.Oem6 => "]",
        Key.Oem7 => "'",
        Key.Oem8 => "OEM 8",
        Key.Oem102 => "ISO extra key",
        _ => Regex.Replace(key.ToString(), @"(?<=[a-z])(?=[A-Z])", " "),
    };
}

