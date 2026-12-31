using System;
using System.Windows;
using System.Windows.Controls;

namespace DS4WinWPF.DS4Forms;

// Connection, optional input rate, access and emulated controller, in display order.
public sealed class OverviewFactsPanel : Panel
{
    private const double MinimumGap = 8;
    private const double NormalGap = 23;
    private const double FirstRowHeight = 32;
    private const double RateWidth = 121; // Icon and space for 0.00 ms · 0000 Hz or 00.00 ms · 000 Hz.
    private const int RateIndex = 1;
    private bool twoRows;

    public bool TwoRows
    {
        get => twoRows;
        set
        {
            if (twoRows == value) return;
            twoRows = value;
            InvalidateMeasure();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double height = MinHeight;
        int visible = 0;
        double width = 0;
        for (int i = 0; i < InternalChildren.Count; i++)
        {
            var item = InternalChildren[i];
            if (item.Visibility == Visibility.Collapsed) continue;
            double limit = availableSize.Width - width;
            if (TwoRows && double.IsFinite(availableSize.Width))
            {
                double split = ColumnSplit(availableSize.Width);
                limit = visible % 2 == 0 ? split - MinimumGap : availableSize.Width - split;
            }
            if (i == RateIndex) limit = Math.Min(limit, RateWidth);
            item.Measure(new Size(Math.Max(0, limit), double.PositiveInfinity));
            height = Math.Max(height, item.DesiredSize.Height);
            width += SlotWidth(i) + MinimumGap;
            visible++;
        }
        return new Size(Math.Min(availableSize.Width, Math.Max(0, width - MinimumGap)),
            height + (TwoRows ? FirstRowHeight : 0));
    }

    // The rate slot stays fixed even for '--'. The tooltip belongs to the smaller
    // left-aligned child, so none of the reserved space responds to the pointer.
    private double SlotWidth(int index) => index == RateIndex ? RateWidth : InternalChildren[index].DesiredSize.Width;

    private double ColumnSplit(double width) => InternalChildren[RateIndex].Visibility == Visibility.Collapsed
        ? width / 2
        : Math.Clamp(width - RateWidth, width * 0.4, width / 2);

    protected override Size ArrangeOverride(Size finalSize)
    {
        double remaining = finalSize.Width;
        int count = 0;
        for (int i = 0; i < InternalChildren.Count; i++)
        {
            if (InternalChildren[i].Visibility == Visibility.Collapsed) continue;
            remaining -= SlotWidth(i);
            count++;
        }
        double gap = Math.Clamp(Math.Floor(remaining / Math.Max(1, count - 1)), MinimumGap, NormalGap);
        int visible = 0;
        double left = 0;
        for (int i = 0; i < InternalChildren.Count; i++)
        {
            var item = InternalChildren[i];
            if (item.Visibility == Visibility.Collapsed) continue;
            if (TwoRows)
            {
                double split = ColumnSplit(finalSize.Width);
                bool firstRow = visible < 2;
                bool firstColumn = visible % 2 == 0;
                item.Arrange(new Rect(firstColumn ? 0 : split, firstRow ? 0 : FirstRowHeight,
                    Math.Max(0, firstColumn ? split - MinimumGap : finalSize.Width - split),
                    firstRow ? FirstRowHeight : Math.Max(0, finalSize.Height - FirstRowHeight)));
            }
            else
            {
                double width = Math.Max(0, Math.Min(SlotWidth(i), finalSize.Width - left));
                item.Arrange(new Rect(left, 0, width, finalSize.Height));
                left += width + gap;
            }
            visible++;
        }
        return finalSize;
    }
}
