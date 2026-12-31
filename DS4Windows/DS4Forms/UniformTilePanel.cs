using System;
using System.Windows;
using System.Windows.Controls;

namespace DS4WinWPF.DS4Forms;

// Profiles and Button Mapping share the available width between whole columns.
// Keep the last row on the same grid as full rows.
public sealed class UniformTilePanel : Panel
{
    public static readonly DependencyProperty MinimumTileWidthProperty = DependencyProperty.Register(
        nameof(MinimumTileWidth), typeof(double), typeof(UniformTilePanel),
        new FrameworkPropertyMetadata(160d, FrameworkPropertyMetadataOptions.AffectsMeasure),
        value => (double)value > 0 && double.IsFinite((double)value));

    public static readonly DependencyProperty ColumnSpacingProperty = DependencyProperty.Register(
        nameof(ColumnSpacing), typeof(double), typeof(UniformTilePanel),
        new FrameworkPropertyMetadata(6d, FrameworkPropertyMetadataOptions.AffectsMeasure),
        value => (double)value >= 0 && double.IsFinite((double)value));

    public double MinimumTileWidth
    {
        get => (double)GetValue(MinimumTileWidthProperty);
        set => SetValue(MinimumTileWidthProperty, value);
    }

    public double ColumnSpacing
    {
        get => (double)GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    private double rowHeight;

    private int ColumnCount(double width) =>
        Math.Max(1, (int)Math.Min(InternalChildren.Count, (width + ColumnSpacing) / (MinimumTileWidth + ColumnSpacing)));

    private double TileWidth(double width, int columns) =>
        (width - (columns - 1) * ColumnSpacing) / columns;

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
        return new Size(columns * widest + (columns - 1) * ColumnSpacing, rows * rowHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int columns = ColumnCount(finalSize.Width);
        double width = TileWidth(finalSize.Width, columns);
        double pitch = width + ColumnSpacing;
        for (int i = 0; i < InternalChildren.Count; i++)
            InternalChildren[i].Arrange(new Rect(i % columns * pitch, i / columns * rowHeight, width, rowHeight));
        return finalSize;
    }
}
