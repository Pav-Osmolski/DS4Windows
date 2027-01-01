using System;
using System.Windows;
using System.Windows.Controls;

namespace DS4WinWPF.DS4Forms;

// Keep the explanation on the right until it would force the status onto a third line.
public sealed class TriggerLabStatusPanel : Panel
{
    private const double ColumnGap = 10;
    private const double RowGap = 4;
    private bool stacked;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count != 2) return default;
        var status = InternalChildren[0];
        var explanation = InternalChildren[1];
        var unbounded = new Size(double.PositiveInfinity, double.PositiveInfinity);
        explanation.Measure(unbounded);
        status.Measure(unbounded);
        double lineHeight = status.DesiredSize.Height;
        double reserved = explanation.DesiredSize.Width + ColumnGap;
        double remaining = availableSize.Width - reserved;

        // Always try the inline layout first, even when growing from the stacked layout.
        if (remaining > 0)
            status.Measure(new Size(remaining, double.PositiveInfinity));
        // Use the midpoint between two and three lines to allow for DPI rounding.
        stacked = remaining <= 0 || status.DesiredSize.Height > 2.5 * lineHeight;
        if (!stacked)
            return new Size(status.DesiredSize.Width + reserved,
                Math.Max(status.DesiredSize.Height, explanation.DesiredSize.Height));

        var fullRow = new Size(availableSize.Width, double.PositiveInfinity);
        status.Measure(fullRow);
        explanation.Measure(fullRow);
        return new Size(Math.Max(status.DesiredSize.Width, explanation.DesiredSize.Width),
            status.DesiredSize.Height + RowGap + explanation.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (InternalChildren.Count != 2) return finalSize;
        var status = InternalChildren[0];
        var explanation = InternalChildren[1];
        if (stacked)
        {
            double height = status.DesiredSize.Height;
            status.Arrange(new Rect(0, 0, finalSize.Width, height));
            explanation.Arrange(new Rect(0, height + RowGap, finalSize.Width, explanation.DesiredSize.Height));
        }
        else
        {
            double width = explanation.DesiredSize.Width;
            double left = finalSize.Width - width;
            status.Arrange(new Rect(0, 0, Math.Max(0, left - ColumnGap), finalSize.Height));
            explanation.Arrange(new Rect(left, 0, width, finalSize.Height));
        }
        return finalSize;
    }
}
