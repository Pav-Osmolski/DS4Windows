using System;
using System.Windows;
using System.Windows.Controls;

namespace DS4WinWPF.DS4Forms;

// StackPanel provides item-based scrolling, including for wheel, keyboard and thumb input.
public sealed class ControllerCardPanel : StackPanel
{
    private const int MaxCards = 4;

    // The sidebar reserves room for navigation. Device Options can use all available height.
    public double ReservedHeight { get; set; }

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
            double rows = Math.Clamp(Math.Floor((availableSize.Height - ReservedHeight) / pitch), 2, MaxCards);
            availableSize.Height = Math.Min(availableSize.Height, rows * pitch);
        }

        return base.MeasureOverride(availableSize);
    }
}
