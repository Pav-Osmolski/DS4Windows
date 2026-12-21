using System;
using System.Windows;
using System.Windows.Controls;

namespace DS4WinWPF.DS4Forms;

// StackPanel provides item-based scrolling, including for wheel, keyboard and thumb input.
public sealed class SidebarControllerPanel : StackPanel
{
    private const int MaxCards = 4;
    // Keep the navigation heading and roughly seven tabs in reach. Short windows
    // retain the two-card layout and scroll the navigation separately.
    private const double NavigationReserve = 326;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count == 0)
            return base.MeasureOverride(availableSize);

        // Every card has the same single-line fields and artwork. Use the measured
        // pitch (including margins) so layout rounding follows the current DPI.
        UIElement card = InternalChildren[0];
        card.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        double pitch = card.DesiredSize.Height;
        if (pitch > 0)
        {
            double rows = Math.Clamp(Math.Floor((availableSize.Height - NavigationReserve) / pitch), 2, MaxCards);
            availableSize.Height = Math.Min(availableSize.Height, rows * pitch);
        }

        return base.MeasureOverride(availableSize);
    }
}
