namespace Mousy.Core;

/// <summary>How many grid columns and rows a tile covers.</summary>
public readonly record struct TileSpan(int Columns, int Rows);

/// <summary>Where a tile lands on the grid: its first column and row, and the span it covers there.</summary>
public readonly record struct TilePlacement(int Column, int Row, int Columns, int Rows);

/// <summary>
/// The bento grid: a column count for a width, dense packing of tile spans (each tile takes the first free place,
/// left to right then top to bottom, so later small tiles fill the holes left by wide ones) and row heights that fit
/// what each tile shows.
/// </summary>
public static class BentoGrid
{
    /// <summary>Columns of a wide window; a tile spanning them is full width.</summary>
    public const int MaxColumns = 4;

    /// <summary>The most columns of at least minColumnWidth that fit the width, from 1 to maxColumns; maxColumns for an unbounded width.</summary>
    public static int ColumnCountFor(double width, double minColumnWidth, int maxColumns, double gap)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxColumns, 1);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minColumnWidth);
        if (!double.IsFinite(width))
        {
            return maxColumns;
        }

        double fitting = Math.Floor((width + gap) / (minColumnWidth + gap));
        return (int)Math.Clamp(fitting, 1, maxColumns);
    }

    /// <summary>One placement per span, in order. A span wider than the grid is narrowed to it; a span under 1 counts as 1.</summary>
    public static IReadOnlyList<TilePlacement> Pack(IReadOnlyList<TileSpan> spans, int columnCount)
    {
        ArgumentNullException.ThrowIfNull(spans);
        ArgumentOutOfRangeException.ThrowIfLessThan(columnCount, 1);
        List<bool[]> taken = [];
        List<TilePlacement> placements = new(spans.Count);
        foreach (TileSpan span in spans)
        {
            TilePlacement placement = FirstFree(taken, Math.Clamp(span.Columns, 1, columnCount), Math.Max(span.Rows, 1), columnCount);
            Take(taken, placement, columnCount);
            placements.Add(placement);
        }

        return placements;
    }

    /// <summary>
    /// Grows packed tiles into the holes no later tile could fill: each tile first widens over the free cells on its
    /// right, then lengthens over the free cells below it, never past the last row. A packed grid has no hole left.
    /// </summary>
    public static IReadOnlyList<TilePlacement> FillHoles(IReadOnlyList<TilePlacement> placements, int columnCount)
    {
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentOutOfRangeException.ThrowIfLessThan(columnCount, 1);
        List<bool[]> taken = [];
        foreach (TilePlacement placement in placements)
        {
            Take(taken, placement, columnCount);
        }

        TilePlacement[] grown = [.. placements.Select(placement => Grow(taken, placement, columnCount, 1, 0))];
        return [.. grown.Select(placement => Grow(taken, placement, columnCount, 0, 1))];
    }

    /// <summary>
    /// The height of each row:the tallest one-row tile in it, then each taller tile grows the last row it spans by
    /// what it still lacks. heights[i] is what the tile of placements[i] needs.
    /// </summary>
    public static IReadOnlyList<double> RowHeights(IReadOnlyList<TilePlacement> placements, IReadOnlyList<double> heights, double gap)
    {
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentNullException.ThrowIfNull(heights);
        if (placements.Count != heights.Count)
        {
            throw new ArgumentException($"{heights.Count} heights for {placements.Count} placements.", nameof(heights));
        }

        double[] rows = new double[placements.Count == 0 ? 0 : placements.Max(placement => placement.Row + placement.Rows)];
        foreach ((TilePlacement placement, double height) in placements.Zip(heights).Where(tile => tile.First.Rows == 1))
        {
            rows[placement.Row] = Math.Max(rows[placement.Row], height);
        }

        foreach ((TilePlacement placement, double height) in placements.Zip(heights).Where(tile => tile.First.Rows > 1))
        {
            double missing = height - Length(rows, placement.Row, placement.Rows, gap);
            rows[placement.Row + placement.Rows - 1] += Math.Max(missing, 0);
        }

        return rows;
    }

    /// <summary>The length of count cells from start, gaps between them included.</summary>
    public static double Length(IReadOnlyList<double> sizes, int start, int count, double gap)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        return sizes.Skip(start).Take(count).Sum() + (gap * Math.Max(count - 1, 0));
    }

    private static TilePlacement FirstFree(List<bool[]> taken, int columns, int rows, int columnCount)
    {
        // Rows past the last taken one are empty, so the search always ends.
        for (int row = 0; ; row++)
        {
            for (int column = 0; column + columns <= columnCount; column++)
            {
                TilePlacement candidate = new(column, row, columns, rows);
                if (IsFree(taken, candidate))
                {
                    return candidate;
                }
            }
        }
    }

    // Adds one column (across = 1) or one row (down = 1) at a time while the strip it would cover is free and inside the grid.
    private static TilePlacement Grow(List<bool[]> taken, TilePlacement placement, int columnCount, int across, int down)
    {
        while (true)
        {
            TilePlacement strip = across == 1
                ? new(placement.Column + placement.Columns, placement.Row, 1, placement.Rows)
                : new(placement.Column, placement.Row + placement.Rows, placement.Columns, 1);
            if (strip.Column + strip.Columns > columnCount || strip.Row + strip.Rows > taken.Count || !IsFree(taken, strip))
            {
                return placement;
            }

            Take(taken, strip, columnCount);
            placement = placement with { Columns = placement.Columns + across, Rows = placement.Rows + down };
        }
    }

    private static bool IsFree(List<bool[]> taken, TilePlacement placement)
    {
        for (int row = placement.Row; row < Math.Min(placement.Row + placement.Rows, taken.Count); row++)
        {
            for (int column = placement.Column; column < placement.Column + placement.Columns; column++)
            {
                if (taken[row][column])
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void Take(List<bool[]> taken, TilePlacement placement, int columnCount)
    {
        while (taken.Count < placement.Row + placement.Rows)
        {
            taken.Add(new bool[columnCount]);
        }

        for (int row = placement.Row; row < placement.Row + placement.Rows; row++)
        {
            Array.Fill(taken[row], true, placement.Column, placement.Columns);
        }
    }
}
