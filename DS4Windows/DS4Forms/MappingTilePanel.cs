using System;
using System.Windows;
using System.Windows.Controls;

namespace DS4WinWPF.DS4Forms;

// The scroll viewer supplies the usable width after padding and the compact bar.
// Keep the last row on the same grid as full rows.
public sealed class MappingTilePanel : Panel
{
    private const double MinimumTileWidth = 160;
    private const double Gap = 6;
    private double rowHeight;

    private int ColumnCount(double width) =>
        Math.Max(1, (int)Math.Min(InternalChildren.Count, (width + Gap) / (MinimumTileWidth + Gap)));

    private static double TileWidth(double width, int columns) =>
        (width - (columns - 1) * Gap) / columns;

    protected override Size MeasureOverride(Size availableSize)
    {
        int columns = ColumnCount(availableSize.Width);
        var constraint = new Size(TileWidth(availableSize.Width, columns), double.PositiveInfinity);
        double widest = 0;
        rowHeight = 0;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(constraint);
            widest = Math.Max(widest, child.DesiredSize.Width);
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
        }

        int rows = (InternalChildren.Count + columns - 1) / columns;
        return new Size(columns * widest + (columns - 1) * Gap, rows * rowHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int columns = ColumnCount(finalSize.Width);
        double width = TileWidth(finalSize.Width, columns);
        for (int i = 0; i < InternalChildren.Count; i++)
            InternalChildren[i].Arrange(new Rect(i % columns * (width + Gap), i / columns * rowHeight, width, rowHeight));
        return finalSize;
    }
}
