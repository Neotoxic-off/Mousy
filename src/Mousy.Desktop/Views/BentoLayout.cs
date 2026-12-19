using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Mousy.Core;
using Mousy.Desktop.ViewModels;
using Windows.Foundation;

namespace Mousy.Desktop.Views;

/// <summary>
/// Lays out an ItemsRepeater as a bento grid: each item's span comes from its tile kind (TileSpans), BentoGrid packs
/// the spans, grows tiles over the holes left and gives each row the height its tallest tile needs; up to four
/// columns, fewer when narrow.
/// </summary>
internal sealed partial class BentoLayout : VirtualizingLayout
{
    /// <summary>Space between tiles, across and down.</summary>
    public const double Gap = 12;

    /// <summary>Below this a column is dropped: a one-column tile keeps room for its title and control.</summary>
    public const double MinColumnWidth = 220;

    private IReadOnlyList<TilePlacement> _placements = [];
    private IReadOnlyList<double> _rowHeights = [];
    private double _columnWidth;

    // Every tile is realized: a device page holds a few dozen at most, so nothing is virtualized.
    protected override Size MeasureOverride(VirtualizingLayoutContext context, Size availableSize)
    {
        UIElement[] children = [.. Enumerable.Range(0, context.ItemCount).Select(index => context.GetOrCreateElementAt(index))];
        int columns = BentoGrid.ColumnCountFor(availableSize.Width, MinColumnWidth, BentoGrid.MaxColumns, Gap);
        double width = double.IsFinite(availableSize.Width) ? availableSize.Width : (columns * MinColumnWidth) + ((columns - 1) * Gap);
        _columnWidth = Math.Max((width - ((columns - 1) * Gap)) / columns, 0);
        IReadOnlyList<TilePlacement> packed = BentoGrid.Pack([.. Enumerable.Range(0, context.ItemCount).Select(index => SpanOf(context.GetItemAt(index)))], columns);
        _placements = BentoGrid.FillHoles(packed, columns);

        double[] heights = new double[children.Length];
        for (int index = 0; index < children.Length; index++)
        {
            children[index].Measure(new Size(WidthOf(_placements[index]), double.PositiveInfinity));
            heights[index] = children[index].DesiredSize.Height;
        }

        _rowHeights = BentoGrid.RowHeights(_placements, heights, Gap);
        return new Size(width, BentoGrid.Length(_rowHeights, 0, _rowHeights.Count, Gap));
    }

    protected override Size ArrangeOverride(VirtualizingLayoutContext context, Size finalSize)
    {
        for (int index = 0; index < context.ItemCount && index < _placements.Count; index++)
        {
            TilePlacement placement = _placements[index];
            double left = placement.Column * (_columnWidth + Gap);
            double top = BentoGrid.Length(_rowHeights, 0, placement.Row, Gap) + (placement.Row > 0 ? Gap : 0);
            context.GetOrCreateElementAt(index).Arrange(new Rect(left, top, WidthOf(placement), BentoGrid.Length(_rowHeights, placement.Row, placement.Rows, Gap)));
        }

        return finalSize;
    }

    // An item that is no tile takes one cell.
    private static TileSpan SpanOf(object item) => item is ITile tile ? TileSpans.Of(tile.Kind) : new TileSpan(1, 1);

    private double WidthOf(TilePlacement placement) => (placement.Columns * _columnWidth) + ((placement.Columns - 1) * Gap);
}
