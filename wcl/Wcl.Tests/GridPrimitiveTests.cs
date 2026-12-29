using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class GridPrimitiveTests
{
    [Fact]
    public void GridLengthRepresentsPixelAutoAndWeightedStar()
    {
        Assert.Equal(WclGridUnitType.Pixel, WclGridLength.Pixel(120).UnitType);
        Assert.Equal(120, WclGridLength.Pixel(120).Value);
        Assert.Equal(WclGridUnitType.Auto, WclGridLength.Auto.UnitType);
        Assert.Equal(WclGridUnitType.Star, WclGridLength.Star(2).UnitType);
        Assert.Equal(2, WclGridLength.Star(2).Value);
        Assert.Equal("2*", WclGridLength.Star(2).ToString());
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-1)]
    public void GridLengthRejectsInvalidPixelAndStarValues(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WclGridLength.Pixel(value));
        Assert.Throws<ArgumentOutOfRangeException>(() => WclGridLength.Star(value));
    }

    [Fact]
    public void DefinitionsDefaultToOneStarAndExposeAxisSpecificNames()
    {
        var row = new WclRowDefinition();
        var column = new WclColumnDefinition();

        Assert.Equal(WclGridLength.Star(), row.Height);
        Assert.Equal(WclGridLength.Star(), column.Width);
        row.Height = WclGridLength.Auto;
        column.Width = WclGridLength.Pixel(64);
        Assert.Equal(WclGridLength.Auto, row.Length);
        Assert.Equal(WclGridLength.Pixel(64), column.Length);
    }

    [Fact]
    public void AttachedPlacementPropertiesUseWinUiDefaults()
    {
        var child = new FrameworkElement();

        Assert.Equal(0, child.GetValue(WclGridProperties.RowProperty));
        Assert.Equal(0, child.GetValue(WclGridProperties.ColumnProperty));
        Assert.Equal(1, child.GetValue(WclGridProperties.RowSpanProperty));
        Assert.Equal(1, child.GetValue(WclGridProperties.ColumnSpanProperty));

        child.SetValue(WclGridProperties.RowProperty, 2);
        child.SetValue(WclGridProperties.ColumnSpanProperty, 3);
        Assert.Equal(2, child.GetValue(WclGridProperties.RowProperty));
        Assert.Equal(3, child.GetValue(WclGridProperties.ColumnSpanProperty));
    }

    [Fact]
    public void AttachedPlacementPropertiesRejectInvalidIndicesAndSpans()
    {
        var child = new FrameworkElement();
        Assert.Throws<ArgumentException>(() => child.SetValue(WclGridProperties.RowProperty, -1));
        Assert.Throws<ArgumentException>(() => child.SetValue(WclGridProperties.ColumnProperty, -1));
        Assert.Throws<ArgumentException>(() => child.SetValue(WclGridProperties.RowSpanProperty, 0));
        Assert.Throws<ArgumentException>(() => child.SetValue(WclGridProperties.ColumnSpanProperty, -1));
    }
}
