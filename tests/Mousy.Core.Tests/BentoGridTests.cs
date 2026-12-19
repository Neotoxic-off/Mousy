using Mousy.Core;

namespace Mousy.Core.Tests;

public sealed class BentoGridTests
{
    private const double Gap = 12;

    public static TheoryData<double, int> Widths => new()
    {
        { 1052, 4 },
        { 2000, 4 },
        { 916, 4 },
        { 915, 3 },
        { 700, 3 },
        { 452, 2 },
        { 451, 1 },
        { 100, 1 },
        { 0, 1 },
        { -50, 1 },
        { double.PositiveInfinity, 4 },
        { double.NaN, 4 },
    };

    public static TheoryData<TileSpan[], int, TilePlacement[]> Packings => new()
    {
        { [], 4, [] },
        { [new(1, 1)], 4, [new(0, 0, 1, 1)] },
        { [new(9, 1)], 4, [new(0, 0, 4, 1)] },
        { [new(0, 0)], 4, [new(0, 0, 1, 1)] },
        { [new(4, 1), new(1, 1)], 2, [new(0, 0, 2, 1), new(0, 1, 1, 1)] },
        { [new(2, 1), new(4, 1), new(2, 1)], 4, [new(0, 0, 2, 1), new(0, 1, 4, 1), new(2, 0, 2, 1)] },
        { [new(2, 2), new(1, 1), new(1, 1), new(2, 1)], 4, [new(0, 0, 2, 2), new(2, 0, 1, 1), new(3, 0, 1, 1), new(2, 1, 2, 1)] },
        { [new(2, 2), new(1, 1), new(1, 1), new(2, 1)], 2, [new(0, 0, 2, 2), new(0, 2, 1, 1), new(1, 2, 1, 1), new(0, 3, 2, 1)] },
        { [new(1, 1), new(1, 1), new(1, 1)], 1, [new(0, 0, 1, 1), new(0, 1, 1, 1), new(0, 2, 1, 1)] },
    };

    public static TheoryData<TilePlacement[], TilePlacement[]> Holes => new()
    {
        { [], [] },
        { [new(0, 0, 4, 1)], [new(0, 0, 4, 1)] },
        { [new(0, 0, 1, 1), new(1, 0, 1, 1)], [new(0, 0, 1, 1), new(1, 0, 3, 1)] },
        { [new(0, 0, 1, 1), new(1, 0, 1, 1), new(2, 0, 1, 1), new(0, 1, 2, 1)], [new(0, 0, 1, 1), new(1, 0, 1, 1), new(2, 0, 2, 1), new(0, 1, 4, 1)] },
        { [new(0, 0, 2, 2), new(2, 0, 1, 1), new(3, 0, 1, 1)], [new(0, 0, 2, 2), new(2, 0, 1, 2), new(3, 0, 1, 2)] },
    };

    [Theory]
    [MemberData(nameof(Holes))]
    public void FillHoles_GrowsTilesRightThenDownIntoFreeCells(TilePlacement[] placements, TilePlacement[] expected)
    {
        BentoGrid.FillHoles(placements, 4).Should().Equal(expected);
    }

    [Theory]
    [MemberData(nameof(Widths))]
    public void ColumnCountFor_FitsColumnsOfTheMinimumWidth(double width, int expected)
    {
        BentoGrid.ColumnCountFor(width, 220, BentoGrid.MaxColumns, Gap).Should().Be(expected);
    }

    [Fact]
    public void ColumnCountFor_WithNoColumn_Throws()
    {
        Action count = () => BentoGrid.ColumnCountFor(500, 220, 0, Gap);

        count.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [MemberData(nameof(Packings))]
    public void Pack_PlacesEachTileAtTheFirstFreePlace(TileSpan[] spans, int columns, TilePlacement[] expected)
    {
        BentoGrid.Pack(spans, columns).Should().Equal(expected);
    }

    [Fact]
    public void Pack_WithNoColumn_Throws()
    {
        Action pack = () => BentoGrid.Pack([new(1, 1)], 0);

        pack.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RowHeights_WithoutTiles_IsEmpty()
    {
        BentoGrid.RowHeights([], [], Gap).Should().BeEmpty();
    }

    [Fact]
    public void RowHeights_TakeTheTallestTileOfEachRow()
    {
        TilePlacement[] placements = [new(0, 0, 1, 1), new(1, 0, 1, 1), new(0, 1, 2, 1)];

        BentoGrid.RowHeights(placements, [80, 120, 60], Gap).Should().Equal(120, 60);
    }

    [Fact]
    public void RowHeights_GrowTheLastRowATallTileSpans()
    {
        TilePlacement[] placements = [new(0, 0, 2, 2), new(2, 0, 1, 1), new(2, 1, 2, 1)];

        BentoGrid.RowHeights(placements, [300, 100, 120], Gap).Should().Equal(100, 188);
    }

    [Fact]
    public void RowHeights_KeepRowsATallTileAlreadyFits()
    {
        TilePlacement[] placements = [new(0, 0, 2, 2), new(2, 0, 1, 1), new(2, 1, 2, 1)];

        BentoGrid.RowHeights(placements, [150, 100, 120], Gap).Should().Equal(100, 120);
    }

    [Fact]
    public void RowHeights_WithAHeightMissing_Throws()
    {
        Action heights = () => BentoGrid.RowHeights([new(0, 0, 1, 1)], [], Gap);

        heights.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0, 1, 100)]
    [InlineData(0, 2, 312)]
    [InlineData(1, 2, 512)]
    [InlineData(0, 0, 0)]
    public void Length_AddsTheCellsAndTheGapsBetweenThem(int start, int count, double expected)
    {
        BentoGrid.Length([100, 200, 300], start, count, Gap).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, TileKind.ChoicesFew)]
    [InlineData(4, TileKind.ChoicesFew)]
    [InlineData(5, TileKind.ChoicesSome)]
    [InlineData(8, TileKind.ChoicesSome)]
    [InlineData(9, TileKind.ChoicesMany)]
    [InlineData(16, TileKind.ChoicesMany)]
    public void ChoicesKindFor_SizesTheTileByItsChoiceCount(int choiceCount, TileKind expected)
    {
        TileSpans.ChoicesKindFor(choiceCount).Should().Be(expected);
    }

    [Fact]
    public void Of_GivesEveryKindASpanThatFitsTheGrid()
    {
        TileSpan[] spans = [.. Enum.GetValues<TileKind>().Select(TileSpans.Of)];

        spans.Should().OnlyContain(span => span.Columns >= 1 && span.Columns <= BentoGrid.MaxColumns && span.Rows >= 1);
    }

    [Theory]
    [InlineData(TileKind.Toggle, 1, 1)]
    [InlineData(TileKind.Slider, 2, 1)]
    [InlineData(TileKind.ChoicesMany, 4, 1)]
    [InlineData(TileKind.DpiStages, 4, 1)]
    [InlineData(TileKind.Buttons, 4, 1)]
    [InlineData(TileKind.Feature, 1, 1)]
    [InlineData(TileKind.DevicePicture, 2, 2)]
    public void Of_SizesATileByWhatItShows(TileKind kind, int columns, int rows)
    {
        TileSpans.Of(kind).Should().Be(new TileSpan(columns, rows));
    }
}
