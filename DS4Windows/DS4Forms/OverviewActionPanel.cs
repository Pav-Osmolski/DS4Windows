using System;
using System.Windows;
using System.Windows.Controls;

namespace DS4WinWPF.DS4Forms;

public sealed class OverviewActionPanel : Panel
{
    private const double Spacing = 8;

    protected override Size MeasureOverride(Size availableSize)
    {
        var buttonSpace = new Size(availableSize.Width, double.PositiveInfinity);
        foreach (UIElement button in InternalChildren)
            button.Measure(buttonSpace);

        return LayoutRows(availableSize.Width, arrange: false);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        LayoutRows(finalSize.Width, arrange: true);
        return finalSize;
    }

    private Size LayoutRows(double availableWidth, bool arrange)
    {
        double rowWidth = 0;
        double rowHeight = 0;
        double widestRow = 0;
        double top = 0;
        int rowStart = 0;
        int buttonsInRow = 0;

        for (int i = 0; i < InternalChildren.Count; i++)
        {
            var button = InternalChildren[i];
            if (button.Visibility == Visibility.Collapsed)
                continue;

            var size = button.DesiredSize;
            if (buttonsInRow > 0 && rowWidth + Spacing + size.Width > availableWidth)
            {
                FinishRow(i);
                top += Spacing;
                rowStart = i;
                rowWidth = 0;
                rowHeight = 0;
                buttonsInRow = 0;
            }

            rowWidth += buttonsInRow == 0 ? size.Width : Spacing + size.Width;
            rowHeight = Math.Max(rowHeight, size.Height);
            buttonsInRow++;
        }

        if (buttonsInRow > 0)
            FinishRow(InternalChildren.Count);

        return new Size(widestRow, top);

        void FinishRow(int end)
        {
            if (arrange)
            {
                double left = Math.Max(0, (availableWidth - rowWidth) / 2);
                for (int i = rowStart; i < end; i++)
                {
                    var button = InternalChildren[i];
                    if (button.Visibility == Visibility.Collapsed)
                        continue;

                    double width = button.DesiredSize.Width;
                    button.Arrange(new Rect(left, top, width, rowHeight));
                    left += width + Spacing;
                }
            }

            widestRow = Math.Max(widestRow, rowWidth);
            top += rowHeight;
        }
    }
}
