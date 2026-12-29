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
    public void EmptyAxisGetsAnImplicitStarTrackWhenOtherAxisIsDefined()
    {
        var grid = new WclGrid();
        grid.RowDefinitions.Add(new WclRowDefinition(WclGridLength.Pixel(25)));
        var child = new ProbeElement(10, 10);
        grid.AddChild(child);

        grid.Measure(new WclSize(300, 100));
        grid.Arrange(new WclRect(0, 0, 300, 100));

        Assert.Equal(300, child.LayoutSlot.Width);
        Assert.Equal(25, child.LayoutSlot.Height);
    }

    [Fact]
    public void ZeroWeightStarTrackRemainsZero()
    {
        var grid = new WclGrid();
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Star(0)));
        var child = new ProbeElement(10, 10);
        grid.AddChild(child);

        grid.Measure(new WclSize(200, 80));
        grid.Arrange(new WclRect(0, 0, 200, 80));

        Assert.Equal(0, grid.ColumnDefinitions[0].ActualWidth);
        Assert.Equal(0, child.LayoutSlot.Width);
    }

    [Fact]
    public void SameSpanRangeUsesMaximumDesiredSizeAndDistributesAcrossAutoTracks()
    {
        var grid = new WclGrid();
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Auto));
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Auto));
        var first = new ProbeElement(120, 10);
        var second = new ProbeElement(80, 10);
        first.SetValue(WclGridProperties.ColumnSpanProperty, 2);
        second.SetValue(WclGridProperties.ColumnSpanProperty, 2);
        grid.AddChild(first);
        grid.AddChild(second);

        grid.Measure(new WclSize(300, 50));
        grid.Arrange(new WclRect(0, 0, 300, 50));

        Assert.Equal(60, grid.ColumnDefinitions[0].ActualWidth);
        Assert.Equal(60, grid.ColumnDefinitions[1].ActualWidth);
        Assert.Equal(120, first.LayoutSlot.Width);
    }

    [Fact]
    public void SpanningChildMeasureConstraintIncludesInterTrackSpacing()
    {
        var grid = new WclGrid { ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Pixel(20)));
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Pixel(20)));
        var child = new ProbeElement(10, 10);
        child.SetValue(WclGridProperties.ColumnSpanProperty, 2);
        grid.AddChild(child);

        grid.Measure(new WclSize(100, 50));

        Assert.Equal(50, child.LastConstraint.Width);
    }

    [Fact]
    public void SpanPrefersPixelTrackBeforeGrowingAutoTrack()
    {
        var grid = new WclGrid();
        var pixel = new WclColumnDefinition(WclGridLength.Pixel(40));
        var auto = new WclColumnDefinition(WclGridLength.Auto);
        grid.ColumnDefinitions.Add(pixel);
        grid.ColumnDefinitions.Add(auto);
        var spanning = new ProbeElement(150, 10);
        spanning.SetValue(WclGridProperties.ColumnSpanProperty, 2);
        grid.AddChild(spanning);

        grid.Measure(new WclSize(300, 50));
        grid.Arrange(new WclRect(0, 0, 300, 50));

        Assert.Equal(150, pixel.ActualWidth);
        Assert.Equal(0, auto.ActualWidth);
    }

    [Fact]
    public void SpacingContributesToDesiredSizeAndChildOffsets()
    {
        var grid = new WclGrid { ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Pixel(20)));
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Pixel(20)));
        var first = new ProbeElement(1, 5);
        var second = new ProbeElement(1, 5);
        second.SetValue(WclGridProperties.ColumnProperty, 1);
        grid.AddChild(first);
        grid.AddChild(second);

        grid.Measure(new WclSize(100, 30));
        grid.Arrange(new WclRect(0, 0, 100, 30));

        Assert.Equal(50, grid.DesiredSize.Width);
        Assert.Equal(30, second.LayoutSlot.X);
        Assert.Equal(20, second.LayoutSlot.Width);
    }

    [Fact]
    public void StarMeasureConstraintsAccountForInterTrackSpacing()
    {
        var grid = new WclGrid { ColumnSpacing = 10, RowSpacing = 8 };
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Star()));
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Star()));
        grid.RowDefinitions.Add(new WclRowDefinition(WclGridLength.Star()));
        grid.RowDefinitions.Add(new WclRowDefinition(WclGridLength.Star()));
        var topLeft = new RecordingElement(10, 10);
        var bottomRight = new RecordingElement(10, 10);
        bottomRight.SetValue(WclGridProperties.RowProperty, 1);
        bottomRight.SetValue(WclGridProperties.ColumnProperty, 1);
        grid.AddChild(topLeft);
        grid.AddChild(bottomRight);

        grid.Measure(new WclSize(300, 200));
        grid.Arrange(new WclRect(0, 0, 300, 200));

        Assert.Equal(new WclSize(145, 96), topLeft.Constraints.Single());
        Assert.Equal(new WclSize(145, 96), bottomRight.Constraints.Single());
        Assert.Equal(145, grid.ColumnDefinitions[0].ActualWidth);
        Assert.Equal(145, grid.ColumnDefinitions[1].ActualWidth);
        Assert.Equal(96, grid.RowDefinitions[0].ActualHeight);
        Assert.Equal(96, grid.RowDefinitions[1].ActualHeight);
    }

    [Fact]
    public void ZeroAvailableSizeKeepsPixelAndMinimumTracksButCollapsesStarSpace()
    {
        var grid = new WclGrid();
        var pixel = new WclColumnDefinition(WclGridLength.Pixel(20));
        var minimumStar = new WclColumnDefinition(WclGridLength.Star()) { MinWidth = 5 };
        var zeroStar = new WclColumnDefinition(WclGridLength.Star(0));
        grid.ColumnDefinitions.Add(pixel);
        grid.ColumnDefinitions.Add(minimumStar);
        grid.ColumnDefinitions.Add(zeroStar);
        var child = new ProbeElement(10, 10);
        child.SetValue(WclGridProperties.ColumnProperty, 1);
        grid.AddChild(child);

        grid.Measure(WclSize.Zero);
        grid.Arrange(new WclRect(0, 0, 0, 0));

        Assert.Equal(20, pixel.ActualWidth);
        Assert.Equal(5, minimumStar.ActualWidth);
        Assert.Equal(0, zeroStar.ActualWidth);
        Assert.Equal(new WclRect(20, 0, 5, 0), child.LayoutSlot);
        Assert.Equal(WclSize.Zero, grid.DesiredSize);
    }

    [Fact]
    public void InfiniteConstraintsTreatStarTracksAsContentSizedOnBothAxes()
    {
        var grid = new WclGrid();
        var column = new WclColumnDefinition(WclGridLength.Star());
        var row = new WclRowDefinition(WclGridLength.Star());
        grid.ColumnDefinitions.Add(column);
        grid.RowDefinitions.Add(row);
        var child = new ProbeElement(75, 35);
        grid.AddChild(child);

        grid.Measure(new WclSize(double.PositiveInfinity, double.PositiveInfinity));
        grid.Arrange(new WclRect(0, 0, 30, 20));

        Assert.Equal(75, column.ActualWidth);
        Assert.Equal(35, row.ActualHeight);
        Assert.Equal(new WclRect(0, 0, 75, 35), child.LayoutSlot);
    }

    [Fact]
    public void RowSpanUsesTheSameDeficitDistributionRulesAsColumnSpan()
    {
        var grid = new WclGrid();
        var firstRow = new WclRowDefinition(WclGridLength.Pixel(20));
        var secondRow = new WclRowDefinition(WclGridLength.Auto);
        grid.RowDefinitions.Add(firstRow);
        grid.RowDefinitions.Add(secondRow);
        var spanning = new ProbeElement(10, 120);
        spanning.SetValue(WclGridProperties.RowSpanProperty, 2);
        grid.AddChild(spanning);

        grid.Measure(new WclSize(100, 300));
        grid.Arrange(new WclRect(0, 0, 100, 300));

        Assert.Equal(120, firstRow.ActualHeight);
        Assert.Equal(0, secondRow.ActualHeight);
        Assert.Equal(120, spanning.LayoutSlot.Height);
    }

    [Fact]
    public void CollapsedChildrenDoNotContributeToAutoTrackOrSpanRequirements()
    {
        var grid = new WclGrid();
        var column = new WclColumnDefinition(WclGridLength.Auto);
        grid.ColumnDefinitions.Add(column);
        var visible = new ProbeElement(40, 10);
        var collapsed = new ProbeElement(240, 20) { Visibility = WclVisibility.Collapsed };
        grid.AddChild(visible);
        grid.AddChild(collapsed);

        grid.Measure(new WclSize(300, 100));
        grid.Arrange(new WclRect(0, 0, 300, 100));

        Assert.Equal(40, column.ActualWidth);
        Assert.Equal(new WclRect(0, 0, 0, 0), collapsed.ArrangedRect);
    }

    [Fact]
    public void AutoStarCycleMeasuresGroupTwoTwiceWithBoundedConstraints()
    {
        var grid = new WclGrid();
        grid.RowDefinitions.Add(new WclRowDefinition(WclGridLength.Auto));
        grid.RowDefinitions.Add(new WclRowDefinition(WclGridLength.Star()));
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Auto));
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Star()));
        var groupTwo = new RecordingElement(20, 10);
        groupTwo.SetValue(WclGridProperties.RowProperty, 1);
        var groupThree = new RecordingElement(30, 15);
        groupThree.SetValue(WclGridProperties.ColumnProperty, 1);
        grid.AddChild(groupTwo);
        grid.AddChild(groupThree);

        grid.Measure(new WclSize(300, 200));

        Assert.Equal(2, groupTwo.Constraints.Count);
        Assert.True(double.IsPositiveInfinity(groupTwo.Constraints[0].Height));
        Assert.True(double.IsFinite(groupTwo.Constraints[1].Height));
        Assert.True(double.IsFinite(groupThree.Constraints.Single().Width));
        Assert.True(double.IsPositiveInfinity(groupThree.Constraints.Single().Height));
    }

    [Fact]
    public void AutoDefinitionHonorsMinimumAndMaximum()
    {
        var minGrid = new WclGrid();
        var minColumn = new WclColumnDefinition(WclGridLength.Auto) { MinWidth = 100 };
        minGrid.ColumnDefinitions.Add(minColumn);
        minGrid.Measure(new WclSize(300, 50));
        minGrid.Arrange(new WclRect(0, 0, 300, 50));
        Assert.Equal(100, minColumn.ActualWidth);

        var maxGrid = new WclGrid();
        var maxColumn = new WclColumnDefinition(WclGridLength.Auto) { MaxWidth = 50 };
        maxGrid.ColumnDefinitions.Add(maxColumn);
        maxGrid.AddChild(new ProbeElement(120, 10));
        maxGrid.Measure(new WclSize(300, 50));
        maxGrid.Arrange(new WclRect(0, 0, 300, 50));
        Assert.Equal(50, maxColumn.ActualWidth);
        Assert.Equal(50, maxGrid.DesiredSize.Width);
    }

    [Fact]
    public void StarMaximumRedistributesRemainingSpaceToOtherStars()
    {
        var grid = new WclGrid();
        var capped = new WclColumnDefinition(WclGridLength.Star()) { MaxWidth = 100 };
        var flexible = new WclColumnDefinition(WclGridLength.Star());
        grid.ColumnDefinitions.Add(capped);
        grid.ColumnDefinitions.Add(flexible);

        grid.Measure(new WclSize(400, 50));
        grid.Arrange(new WclRect(0, 0, 400, 50));

        Assert.Equal(100, capped.ActualWidth);
        Assert.Equal(300, flexible.ActualWidth);
    }

    [Fact]
    public void MinimumGreaterThanMaximumUsesMinimumAsEffectiveMaximum()
    {
        var grid = new WclGrid();
        var column = new WclColumnDefinition(WclGridLength.Auto) { MinWidth = 80, MaxWidth = 40 };
        grid.ColumnDefinitions.Add(column);
        grid.Measure(new WclSize(200, 50));
        grid.Arrange(new WclRect(0, 0, 200, 50));
        Assert.Equal(80, column.ActualWidth);
    }

    [Fact]
    public void StarMeasuredWithInfiniteConstraintRetainsContentMinimumForArrange()
    {
        var grid = new WclGrid();
        var column = new WclColumnDefinition(WclGridLength.Star());
        grid.ColumnDefinitions.Add(column);
        grid.AddChild(new ProbeElement(80, 10));

        grid.Measure(new WclSize(double.PositiveInfinity, 50));
        grid.Arrange(new WclRect(0, 0, 50, 50));

        Assert.Equal(80, column.ActualWidth);
    }

    [Fact]
    public void RepeatedMeasureAndArrangeRecomputeStarTracksForEachWindowWidth()
    {
        var grid = new WclGrid();
        var fixedColumn = new WclColumnDefinition(WclGridLength.Pixel(80));
        var flexibleColumn = new WclColumnDefinition(WclGridLength.Star());
        grid.ColumnDefinitions.Add(fixedColumn);
        grid.ColumnDefinitions.Add(flexibleColumn);
        var child = new ProbeElement(10, 10);
        child.SetValue(WclGridProperties.ColumnProperty, 1);
        grid.AddChild(child);

        grid.Measure(new WclSize(300, 100));
        grid.Arrange(new WclRect(0, 0, 300, 100));
        Assert.Equal(220, flexibleColumn.ActualWidth);
        Assert.Equal(80, child.LayoutSlot.X);
        Assert.Equal(220, child.LayoutSlot.Width);

        grid.Measure(new WclSize(140, 60));
        grid.Arrange(new WclRect(0, 0, 140, 60));
        Assert.Equal(60, flexibleColumn.ActualWidth);
        Assert.Equal(80, child.LayoutSlot.X);
        Assert.Equal(60, child.LayoutSlot.Width);

        grid.Measure(new WclSize(500, 120));
        grid.Arrange(new WclRect(0, 0, 500, 120));
        Assert.Equal(420, flexibleColumn.ActualWidth);
        Assert.Equal(420, child.LayoutSlot.Width);
    }

    [Fact]
    public void NarrowGridKeepsPixelAndMinimumTracksAndAllowsOverflow()
    {
        var grid = new WclGrid();
        var pixel = new WclColumnDefinition(WclGridLength.Pixel(90));
        var minimumStar = new WclColumnDefinition(WclGridLength.Star()) { MinWidth = 40 };
        grid.ColumnDefinitions.Add(pixel);
        grid.ColumnDefinitions.Add(minimumStar);
        var child = new ProbeElement(10, 10);
        child.SetValue(WclGridProperties.ColumnProperty, 1);
        grid.AddChild(child);

        grid.Measure(new WclSize(100, 30));
        grid.Arrange(new WclRect(0, 0, 100, 30));

        Assert.Equal(90, pixel.ActualWidth);
        Assert.Equal(40, minimumStar.ActualWidth);
        Assert.Equal(new WclRect(90, 0, 40, 30), child.LayoutSlot);
        Assert.Equal(130, grid.ColumnDefinitions.Sum(x => x.ActualWidth));
    }

    [Fact]
    public void DefinitionMinMaxRejectInvalidValues()
    {
        var row = new WclRowDefinition();
        var column = new WclColumnDefinition();
        Assert.Throws<ArgumentOutOfRangeException>(() => row.MinHeight = double.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => row.MaxHeight = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => column.MinWidth = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => column.MaxWidth = double.NegativeInfinity);
    }

    [Fact]
    public void DefinitionMinMaxChangesInvalidateMeasure()
    {
        var grid = new WclGrid();
        var column = new WclColumnDefinition(WclGridLength.Auto);
        grid.ColumnDefinitions.Add(column);
        grid.Measure(new WclSize(100, 50));
        grid.Arrange(new WclRect(0, 0, 100, 50));
        column.MinWidth = 25;
        Assert.False(grid.IsMeasureValid);
        Assert.False(grid.IsArrangeValid);
    }

    [Fact]
    public void DefinitionCollectionMutationDuringMeasureIsRejectedAtomically()
    {
        var grid = new WclGrid();
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Pixel(20)));
        grid.AddChild(new ActionElement(() =>
            grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Auto))));

        Assert.Throws<InvalidOperationException>(() => grid.Measure(new WclSize(100, 50)));
        Assert.Single(grid.ColumnDefinitions);
    }

    [Fact]
    public void DefinitionLengthMutationDuringMeasureIsRejectedWithoutChangingValue()
    {
        var grid = new WclGrid();
        var column = new WclColumnDefinition(WclGridLength.Pixel(20));
        grid.ColumnDefinitions.Add(column);
        grid.AddChild(new ActionElement(() => column.Width = WclGridLength.Pixel(40)));

        Assert.Throws<InvalidOperationException>(() => grid.Measure(new WclSize(100, 50)));
        Assert.Equal(WclGridLength.Pixel(20), column.Width);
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

    private sealed class ActionElement(Action action) : FrameworkElement
    {
        protected override WclSize MeasureOverride(WclSize availableSize)
        {
            action();
            return WclSize.Zero;
        }
    }

    private sealed class RecordingElement(double width, double height) : FrameworkElement
    {
        public List<WclSize> Constraints { get; } = new();
        protected override WclSize MeasureOverride(WclSize availableSize)
        {
            Constraints.Add(availableSize);
            return new WclSize(width, height);
        }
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
