using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DS4WinWPF.DS4Forms.Themes;

internal enum LogSyntaxKind { Parameter, Value, Comment, Constant, Entity, Keyword, Storage, String, Variable }

internal readonly record struct LogToken(int Start, int Length, LogSyntaxKind Kind);

internal static partial class LogSyntax
{
    // Limit the work and the number of colour spans per row. The caller still displays
    // all text between and after these spans, including long exception details.
    private const int MaxCharacters = 8192;
    private const int MaxTokens = 128;

    // Consume quoted text, URLs and paths as units before considering their contents.
    // The alternatives in each repetition have disjoint prefixes.
    [GeneratedRegex("""
        (?<!\S) (?: // | \# (?!\d) ) [^\r\n]*
        | (?<![\w\\]) (?:
            " (?: [^"\\\r\n] | \\[^\r\n] )* "
          | ' (?: [^'\\\r\n] | \\[^\r\n] )* '
          | [a-z]:[\\/] [^\r\n"<>:|?*=,;]{1,512}? \. (?:exe|dll|sys|msi|xml|json|log|zip|txt|config)\b
          | (?: https?:// | [a-z]:[\\/] | \\\\ | (?:HID|USB|BTHENUM)\\ ) [^\s"'<>,;]+
          | %\w+% | \$\{[\w.]+\} | \$[\w:]+ | \{[\w.]+\}
          | (?: [a-f0-9]{2} [:-] ){5} [a-f0-9]{2} \b | [a-f0-9]{4} : [a-f0-9]{4} \b
          | 0x[a-f0-9]+\b
          | (?: v\d+(?:\.\d+)+ | \d+(?:\.\d+){2,} ) (?:-[\w.-]+)? \b
          | [+-]? \d+ (?:\.\d+)? (?: [Ee][+-]?\d+ )?
            (?: [ \t]? (?: % | (?: ms|µs|us|ns|s|Hz|kHz|MHz|dB|KiB|MiB|KB|MB|GB|bytes? )\b ) | \b )
          | protected[ ]before[ ]normal[ ]scan (?==)
          | (?: DualSense[ ]Edge | Xbox[ ](?:360|One(?:[ ]/[ ]Series)?) | DualShock[ ][34]
              | Switch[ ]2(?:[ ]Pro)? | GameCube[ ]Controller | Generic[ ]Joystick | USB/IP ) \b
          | (?: -- )? \w+ (?: [.-]\w+ )*
        )
        """, RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Parts();

    private static readonly HashSet<string> Entities = new(StringComparer.OrdinalIgnoreCase)
    {
        "DS4Windows", "VIIPER", "HidHide", "FakerInput", "ViGEmBus", "Steam", "Bluetooth", "BT",
        "USB", "USB/IP", "XInput", "DirectInput", "OSC", "DualSense", "DualSense Edge", "DualSenseEdge",
        "DualShock", "DualShock 3", "DualShock 4", "DS3", "DS4", "Xbox 360", "Xbox360", "X360",
        "Joy-Con", "Joy-Cons", "Switch 2", "Switch 2 Pro", "SwitchPro", "GameCube", "GameCube Controller",
        "Xbox One", "Xbox One / Series", "Generic Joystick", "ViiperX360", "ViiperDS4", "ViiperDualSense",
        "ViiperDualSenseEdge", "ViiperSwitch2Pro", "ViiperXboxOne", "ViiperGenericJoystick", "ViiperGameCube", "ViiperDS3"
    };

    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "info", "debug", "warn", "warning", "error", "fatal", "failed", "failure", "exception",
        "unavailable", "unsupported", "denied", "timeout", "stalled", "interrupted", "skipped",
        "connected", "disconnected", "reconnecting", "started", "stopped", "restarting", "ready",
        "enabled", "disabled", "success", "completed", "restored", "verified"
    };

    private static readonly HashSet<string> Constants = new(StringComparer.OrdinalIgnoreCase)
    {
        "true", "false", "null", "none", "unknown", "NotObserved", "NaN"
    };

    internal static IEnumerable<LogToken> Tokenize(string message)
    {
        if (string.IsNullOrEmpty(message)) return Array.Empty<LogToken>();
        var text = message.AsSpan(0, Math.Min(message.Length, MaxCharacters));
        List<LogToken> tokens = null;
        foreach (var match in Parts().EnumerateMatches(text))
        {
            var word = text.Slice(match.Index, match.Length);
            var kind = Classify(word, text[..match.Index].TrimEnd(), text[(match.Index + match.Length)..].TrimStart());
            if (kind == null) continue;
            if (kind == LogSyntaxKind.Storage) word = word.TrimEnd(".:)]");
            (tokens ??= []).Add(new(match.Index, word.Length, kind.Value));
            if (tokens.Count >= MaxTokens) break;
        }
        return tokens is null ? Array.Empty<LogToken>() : tokens;
    }

    private static LogSyntaxKind? Classify(ReadOnlySpan<char> word, ReadOnlySpan<char> before, ReadOnlySpan<char> after)
    {
        if (word[0] is '"' or '\'') return LogSyntaxKind.String;
        if (word[0] == '#' || word.StartsWith("//")) return LogSyntaxKind.Comment;
        if (word[0] is '$' or '%' or '{') return LogSyntaxKind.Variable;
        if (word.Contains('\\') || word.Contains('/') && !Entities.GetAlternateLookup<ReadOnlySpan<char>>().Contains(word))
            return LogSyntaxKind.Storage;
        if (word.StartsWith("--") || word is "PID" or "VID" ||
            after.StartsWith("=") && !after.StartsWith("==") && !after.StartsWith("=>"))
            return LogSyntaxKind.Parameter;
        if (word.Contains(':') || word.Length == 17 && word[2] == '-' && word[5] == '-' && word[8] == '-')
            return LogSyntaxKind.Entity;
        if (char.IsAsciiDigit(word[0]) || word[0] is '-' or '+' ||
            word[0] is 'v' or 'V' && word.Length > 1 && char.IsAsciiDigit(word[1]))
            return LogSyntaxKind.Value;
        if (Entities.GetAlternateLookup<ReadOnlySpan<char>>().Contains(word) ||
            word is "Controller" or "Slot" && !after.IsEmpty && char.IsAsciiDigit(after[0]))
            return LogSyntaxKind.Entity;
        if (Keywords.GetAlternateLookup<ReadOnlySpan<char>>().Contains(word)) return LogSyntaxKind.Keyword;
        if (Constants.GetAlternateLookup<ReadOnlySpan<char>>().Contains(word) ||
            word is "Open" && before.EndsWith(":")) return LogSyntaxKind.Constant;
        if (word.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
            word.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
            word.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
            word.EndsWith("Exception", StringComparison.Ordinal))
            return LogSyntaxKind.Storage;
        if (before.EndsWith("=") && !before.EndsWith("==")) return LogSyntaxKind.Value;
        return null;
    }
}
