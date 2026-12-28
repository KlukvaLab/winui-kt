using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class WclGridTests
{
    [Fact]
    public void NoDefinitionsUsesSingleOverlayCell()
    {
        var grid = new WclGrid();
        var first = new ProbeElement(30, 20);
        var second = new ProbeElement(50, 10);
        grid.AddChild(first);
        grid.AddChild(second);

        grid.Measure(new WclSize(100, 80));
        grid.Arrange(new WclRect(0, 0, 100, 80));

        Assert.Equal(new WclSize(50, 20), grid.DesiredSize);
        Assert.Equal(new WclSize(100, 80), first.LastConstraint);
        Assert.Equal(first.LayoutSlot, second.LayoutSlot);
        Assert.Equal(new WclRect(0, 0, 100, 80), first.LayoutSlot);
    }

    [Fact]
    public void WeightedStarColumnsResolveDuringArrange()
    {
        var grid = new WclGrid();
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Star(1)));
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Star(2)));
        var first = new ProbeElement(1, 10);
        var second = new ProbeElement(1, 10);
        second.SetValue(WclGridProperties.ColumnProperty, 1);
        grid.AddChild(first);
        grid.AddChild(second);

        grid.Measure(new WclSize(300, 100));
        grid.Arrange(new WclRect(0, 0, 300, 100));

        Assert.Equal(100, grid.ColumnDefinitions[0].ActualWidth);
        Assert.Equal(200, grid.ColumnDefinitions[1].ActualWidth);
        Assert.Equal(new WclRect(100, 0, 200, 100), second.LayoutSlot);
    }

    [Fact]
    public void AutoTrackUsesLargestChildAndPixelTrackRemainsFixed()
    {
        var grid = new WclGrid();
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Auto));
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Pixel(40)));
        var autoChild = new ProbeElement(70, 10);
        var pixelChild = new ProbeElement(90, 10);
        pixelChild.SetValue(WclGridProperties.ColumnProperty, 1);
        grid.AddChild(autoChild);
        grid.AddChild(pixelChild);

        grid.Measure(new WclSize(200, 100));
        grid.Arrange(new WclRect(0, 0, 200, 100));

        Assert.Equal(70, grid.ColumnDefinitions[0].ActualWidth);
        Assert.Equal(40, grid.ColumnDefinitions[1].ActualWidth);
        Assert.Equal(double.PositiveInfinity, autoChild.LastConstraint.Width);
        Assert.Equal(40, pixelChild.LayoutSlot.Width);
    }

    [Fact]
    public void OutOfRangePlacementClampsToLastTrackAndSpan()
    {
        var grid = new WclGrid();
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Pixel(20)));
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Pixel(30)));
        var child = new ProbeElement(5, 5);
        child.SetValue(WclGridProperties.ColumnProperty, 100);
        child.SetValue(WclGridProperties.ColumnSpanProperty, 100);
        grid.AddChild(child);

        grid.Measure(new WclSize(100, 50));
        grid.Arrange(new WclRect(0, 0, 100, 50));

        Assert.Equal(new WclRect(20, 0, 30, 50), child.LayoutSlot);
    }

    [Fact]
    public void DefinitionAndChildChangesInvalidateLayout()
    {
        var grid = new WclGrid();
        var definition = new WclColumnDefinition(WclGridLength.Star());
        grid.ColumnDefinitions.Add(definition);
        var child = new ProbeElement(10, 10);
        grid.AddChild(child);
        grid.Measure(new WclSize(100, 50));
        grid.Arrange(new WclRect(0, 0, 100, 50));
        Assert.True(grid.IsMeasureValid);
        Assert.True(grid.IsArrangeValid);

        definition.Width = WclGridLength.Pixel(25);
        Assert.False(grid.IsMeasureValid);
        Assert.False(grid.IsArrangeValid);
        grid.Measure(new WclSize(100, 50));
        grid.Arrange(new WclRect(0, 0, 100, 50));
        Assert.Equal(25, definition.ActualWidth);

        child.SetValue(WclGridProperties.ColumnProperty, 1);
        Assert.False(grid.IsMeasureValid);
        Assert.False(grid.IsArrangeValid);
    }

    [Fact]
    public void FrameworkPropertyChangesInvalidateAncestors()
    {
        var parent = new WclGrid();
        var child = new ProbeElement(10, 10);
        parent.AddChild(child);
        parent.Measure(new WclSize(100, 100));
        parent.Arrange(new WclRect(0, 0, 100, 100));
        child.Margin = new WclThickness(2);
        Assert.False(parent.IsMeasureValid);
        Assert.False(parent.IsArrangeValid);
    }

    private sealed class ProbeElement(double width, double height) : FrameworkElement
    {
        public WclSize LastConstraint { get; private set; }
        protected override WclSize MeasureOverride(WclSize availableSize)
        {
            LastConstraint = availableSize;
            return new WclSize(width, height);
        }
    }
}
