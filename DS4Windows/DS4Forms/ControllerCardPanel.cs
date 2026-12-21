using System;
using System.Windows;
using System.Windows.Controls;

namespace DS4WinWPF.DS4Forms;

// StackPanel provides item-based scrolling, including for wheel, keyboard and thumb input.
public sealed class ControllerCardPanel : StackPanel
{
    private const int MaxCards = 4;

    // Inherit the measured navigation height through the list template.
    // Device Options has no navigation to reserve space for.
    internal static readonly DependencyProperty ReservedHeightProperty = DependencyProperty.RegisterAttached(
        "ReservedHeight", typeof(double), typeof(ControllerCardPanel),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.Inherits |
            FrameworkPropertyMetadataOptions.AffectsMeasure));

    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count == 0)
            return base.MeasureOverride(availableSize);

        // Within each list the cards share one layout. Use the measured
        // pitch (including margins) so layout rounding follows the current DPI.
        UIElement card = InternalChildren[0];
        card.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        double pitch = card.DesiredSize.Height;
        if (pitch > 0)
        {
            double reserved = (double)GetValue(ReservedHeightProperty);
            double rows = Math.Clamp(Math.Floor((availableSize.Height - reserved) / pitch), 1, MaxCards);
            availableSize.Height = Math.Min(availableSize.Height, rows * pitch);
        }

        return base.MeasureOverride(availableSize);
    }
}
