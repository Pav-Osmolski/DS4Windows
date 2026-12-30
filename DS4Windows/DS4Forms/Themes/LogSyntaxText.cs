using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace DS4WinWPF.DS4Forms.Themes;

// Draw one formatted string per realized cell. Recycled rows don't need an
// editable WPF document, bindings or a separate element for every token.
public sealed class LogSyntaxText : Control
{
    private const FrameworkPropertyMetadataOptions LayoutOptions =
        FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender;

    public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
        nameof(Message), typeof(string), typeof(LogSyntaxText), new FrameworkPropertyMetadata(string.Empty, LayoutOptions));
    public static readonly DependencyProperty SyntaxBrushesProperty = DependencyProperty.Register(
        nameof(SyntaxBrushes), typeof(Brush[]), typeof(LogSyntaxText), new FrameworkPropertyMetadata(Array.Empty<Brush>(), LayoutOptions));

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

    static LogSyntaxText()
    {
        FocusableProperty.OverrideMetadata(typeof(LogSyntaxText), new FrameworkPropertyMetadata(false));
        ForegroundProperty.OverrideMetadata(typeof(LogSyntaxText),
            new FrameworkPropertyMetadata { AffectsRender = true });
    }

    // Measure and render often run more than once while GridView is sizing.
    // Keep only this cell's current drawing, never the entire log history.
    private readonly record struct LayoutKey(string Message, Brush[] Palette, Brush Foreground, bool Status,
        FontFamily Family, FontStyle Style, FontWeight Weight, FontStretch Stretch, double Size,
        System.Windows.Markup.XmlLanguage Language, FlowDirection Direction, TextFormattingMode Formatting, double Dpi);

    private LayoutKey key;
    private DrawingGroup drawing;
    private Size naturalSize;

    internal double NaturalWidth => naturalSize.Width;

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size constraint)
    {
        EnsureDrawing();
        return naturalSize;
    }

    protected override void OnRender(DrawingContext context)
    {
        EnsureDrawing();
        context.DrawDrawing(drawing);
    }

    private void EnsureDrawing()
    {
        var current = new LayoutKey(Message ?? string.Empty, SyntaxBrushes, Foreground,
            DataContext is LogItem { Warning: true } or LogItem { RequiresAttention: true } or LogItem { Temporary: true },
            FontFamily, FontStyle, FontWeight, FontStretch, FontSize, Language, FlowDirection,
            TextOptions.GetTextFormattingMode(this), VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if (drawing != null && key == current) return;

        var text = new FormattedText(current.Message, current.Language.GetSpecificCulture(), current.Direction,
            new Typeface(current.Family, current.Style, current.Weight, current.Stretch),
            current.Size, current.Foreground, null, current.Formatting, current.Dpi);

        if (current.Palette is { Length: > 0 })
        {
            foreach (var token in LogSyntax.Tokenize(current.Message))
            {
                // Keep severity keywords in the row's own status colour.
                if (current.Status && token.Kind == LogSyntaxKind.Keyword) continue;
                text.SetForegroundBrush(current.Palette[(int)token.Kind], token.Start, token.Length);
            }
        }

        // Drawing first also computes the metrics. Width includes the unstyled
        // tail of long messages, regardless of the current horizontal viewport.
        var content = new DrawingGroup();
        using (var dc = content.Open()) dc.DrawText(text, new Point());
        naturalSize = new Size(text.WidthIncludingTrailingWhitespace, text.Height);
        drawing = content;
        key = current;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new LogTextPeer(this);

    private sealed class LogTextPeer(LogSyntaxText owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;
        protected override string GetClassNameCore() => nameof(LogSyntaxText);
    }
}
