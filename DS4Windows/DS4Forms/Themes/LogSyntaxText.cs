using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace DS4WinWPF.DS4Forms.Themes;

// Only realized Data cells own runs. The original message stays on the log
// item for export, copy and accessibility, independent of the active palette.
public sealed class LogSyntaxText : TextBlock
{
    public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
        nameof(Message), typeof(string), typeof(LogSyntaxText), new PropertyMetadata(string.Empty, Refresh));
    public static readonly DependencyProperty SyntaxBrushesProperty = DependencyProperty.Register(
        nameof(SyntaxBrushes), typeof(Brush[]), typeof(LogSyntaxText), new PropertyMetadata(Array.Empty<Brush>(), Refresh));

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public Brush[] SyntaxBrushes
    {
        get => (Brush[])GetValue(SyntaxBrushesProperty);
        set => SetValue(SyntaxBrushesProperty, value);
    }

    public LogSyntaxText()
    {
        // Recycled cells can receive the same message with different severity.
        DataContextChanged += (_, args) =>
        {
            if (UsesStatusColour(args.OldValue) != UsesStatusColour(args.NewValue))
                UpdateRuns();
        };
    }

    private static bool UsesStatusColour(object item) =>
        item is LogItem { Warning: true } or LogItem { RequiresAttention: true } or LogItem { Temporary: true };

    private static void Refresh(DependencyObject target, DependencyPropertyChangedEventArgs args) =>
        ((LogSyntaxText)target).UpdateRuns();

    private bool highlighted;

    private void UpdateRuns()
    {
        string message = Message ?? string.Empty;
        var brushes = SyntaxBrushes;
        if (highlighted) Inlines.Clear();
        highlighted = false;

        // Standard and high contrast keep the plain TextBlock fast path.
        List<Run> runs = null;
        int offset = 0;
        if (brushes is { Length: > 0 } && message.Length > 0)
        {
            bool preserveStatus = UsesStatusColour(DataContext);
            foreach (var token in LogSyntax.Tokenize(message))
            {
                // Leave 'failed', 'warning' etc. in the row's severity colour.
                if (preserveStatus && token.Kind == LogSyntaxKind.Keyword) continue;
                runs ??= new();
                if (offset < token.Start) runs.Add(new Run(message[offset..token.Start]));
                runs.Add(new Run(message.Substring(token.Start, token.Length))
                {
                    Foreground = brushes[(int)token.Kind]
                });
                offset = token.Start + token.Length;
            }
        }

        if (runs == null)
        {
            Text = message;
            return;
        }

        // The tokenizer bounds the span count. Preserve any unstyled tail as
        // a single run, including whitespace, line breaks and long messages.
        if (offset < message.Length) runs.Add(new Run(message[offset..]));
        if (Text.Length != 0) Text = string.Empty;
        Inlines.AddRange(runs);
        highlighted = true;
    }
}
