using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class RuntimeVisualTreeTests
{
    [Fact]
    public void PanelMaintainsSingleParentAndCanDetachChild()
    {
        var panel = new TestPanel();
        var child = new FrameworkElement();

        panel.AddChild(child);

        Assert.Same(panel, child.Parent);
        Assert.Same(child, Assert.Single(panel.Children));
        Assert.Throws<InvalidOperationException>(() => new TestPanel().AddChild(child));

        Assert.True(panel.RemoveChild(child));
        Assert.Null(child.Parent);
        Assert.Empty(panel.Children);
    }

    [Fact]
    public void VisualTreeRejectsCyclesAndSelfParenting()
    {
        var parent = new TestPanel();
        var child = new TestPanel();
        parent.AddChild(child);

        Assert.Throws<InvalidOperationException>(() => child.AddChild(parent));
        Assert.Throws<InvalidOperationException>(() => parent.AddChild(parent));
    }

    [Fact]
    public void ContentControlReplacesAndDetachesContent()
    {
        var contentControl = new WclContentControl();
        var first = new FrameworkElement();
        var second = new FrameworkElement();

        contentControl.Content = first;
        contentControl.Content = second;

        Assert.Null(first.Parent);
        Assert.Same(contentControl, second.Parent);
        Assert.Same(second, Assert.Single(contentControl.VisualChildren));
        contentControl.Content = null;
        Assert.Null(second.Parent);
        Assert.Empty(contentControl.VisualChildren);
    }

    [Fact]
    public void ContentControlMeasuresAndArrangesContentInsidePadding()
    {
        var control = new WclContentControl { Padding = new WclThickness(5, 3, 7, 9) };
        var child = new FixedElement(20, 10);
        control.Content = child;

        control.Measure(new WclSize(100, 80));
        control.Arrange(new WclRect(10, 20, 60, 40));

        Assert.Equal(new WclSize(32, 22), control.DesiredSize);
        Assert.Equal(new WclRect(15, 23, 48, 28), child.LayoutSlot);
        Assert.Equal(new WclRect(15, 23, 48, 28), child.ArrangedRect);
    }

    [Fact]
    public void ContentControlPaddingInvalidatesMeasureAndRejectsInvalidValues()
    {
        var control = new WclContentControl();
        var child = new FixedElement(20, 10);
        control.Content = child;
        control.Measure(new WclSize(100, 80));
        control.Arrange(new WclRect(0, 0, 100, 80));

        control.Padding = new WclThickness(4);

        Assert.False(control.IsMeasureValid);
        Assert.Throws<ArgumentException>(() => control.Padding = new WclThickness(-1));
    }

    [Fact]
    public void ContentControlAndButtonPresentArbitraryValuesAndVisualContent()
    {
        var button = new WclButton();
        var visual = new WclTextBlock { Text = "Visual" };
        button.Content = visual;

        Assert.Same(visual, button.PresentedContent);
        Assert.Same(button, visual.Parent);
        Assert.Same(visual, Assert.Single(button.VisualChildren));

        button.ContentTemplate = new WclDataTemplate(value =>
            new WclTextBlock { Text = $"Template: {value}" });
        button.Content = "Data";

        var templated = Assert.IsType<WclTextBlock>(button.PresentedContent);
        Assert.Equal("Template: Data", templated.Text);
        Assert.Null(visual.Parent);
        Assert.Same(button, templated.Parent);
    }

    [Fact]
    public void DataTemplateRejectsRecursiveFactoryInvocation()
    {
        WclDataTemplate? template = null;
        template = new WclDataTemplate(_ =>
        {
            template!.Build("nested");
            return new WclTextBlock();
        });

        var exception = Assert.Throws<InvalidOperationException>(() => template.Build("root"));
        Assert.Contains("Recursive WCL template", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DifferentTemplatesCanNestWithinTheMaximumDepth()
    {
        var inner = new WclDataTemplate(_ => new WclTextBlock());
        var outer = new WclDataTemplate(value =>
        {
            _ = inner.Build(value);
            return new WclTextBlock();
        });

        Assert.IsType<WclTextBlock>(outer.Build("item"));
    }

    [Fact]
    public void ContentPresenterMeasuresAndArrangesItsVisualChild()
    {
        var presenter = new WclContentPresenter();
        var child = new FixedElement(30, 12)
        {
            HorizontalAlignment = WclHorizontalAlignment.Center,
            VerticalAlignment = WclVerticalAlignment.Center
        };

        presenter.Content = child;
        presenter.Measure(new WclSize(100, 50));
        presenter.Arrange(new WclRect(10, 20, 80, 40));

        Assert.Equal(new WclSize(30, 12), presenter.DesiredSize);
        Assert.Equal(new WclRect(35, 34, 30, 12), child.ArrangedRect);
        Assert.Same(presenter, child.Parent);

        presenter.Content = null;
        Assert.Null(child.Parent);
        Assert.Empty(presenter.VisualChildren);
    }

    [Fact]
    public void ContentPresenterSupportsArbitraryDataAndRebuildsItsTemplate()
    {
        var presenter = new WclContentPresenter();
        var templateCalls = new List<object?>();
        presenter.ContentTemplate = new WclDataTemplate(value =>
        {
            templateCalls.Add(value);
            return new WclTextBlock { Text = value?.ToString() ?? "(null)" };
        });

        presenter.Content = 42;
        var first = Assert.IsType<WclTextBlock>(presenter.PresentedContent);
        Assert.Equal("42", first.Text);
        Assert.Same(presenter, first.Parent);

        presenter.Content = "next";
        var second = Assert.IsType<WclTextBlock>(presenter.PresentedContent);
        Assert.Equal("next", second.Text);
        Assert.Null(first.Parent);
        Assert.Same(presenter, second.Parent);
        Assert.Equal(new object?[] { null, 42, "next" }, templateCalls);

        presenter.ContentTemplate = null;
        var fallback = Assert.IsType<WclTextBlock>(presenter.PresentedContent);
        Assert.Equal("next", fallback.Text);
        Assert.Null(second.Parent);
    }

    [Fact]
    public void DataContextFlowsThroughVisualTreeAndSupportsLocalOverrideAndClear()
    {
        var root=new TestPanel();var child=new TestPanel();var leaf=new FrameworkElement();root.AddChild(child);child.AddChild(leaf);
        var first=new object();var second=new object();root.DataContext=first;Assert.Same(first,child.DataContext);Assert.Same(first,leaf.DataContext);
        child.DataContext=second;Assert.Same(second,leaf.DataContext);root.DataContext=new object();Assert.Same(second,leaf.DataContext);
        child.ClearDataContext();Assert.Same(root.DataContext,leaf.DataContext);
    }
    [Fact]
    public void DataContextInheritanceTracksVisualReparenting()
    {
        var a=new TestPanel();var b=new TestPanel();var child=new FrameworkElement();var ca=new object();var cb=new object();a.DataContext=ca;b.DataContext=cb;
        a.AddChild(child);Assert.Same(ca,child.DataContext);a.RemoveChild(child);b.AddChild(child);Assert.Same(cb,child.DataContext);
    }
    [Fact]
    public void ElementNameBindingTracksFrameworkElementDataContextReplacement()
    {
        var scope = new WclNameScope();
        var source = new WclTextBlock { DataContext = new BindingData("first") };
        scope.Register("Source", source);
        var target = new WclTextBlock();
        using var binding = WclBindingExpression.BindElementName(target, scope, "Source", "DataContext.Title",
            value => target.Text = value?.ToString() ?? string.Empty);

        Assert.Equal("first", target.Text);
        source.DataContext = new BindingData("second");
        Assert.Equal("second", target.Text);
        source.ClearDataContext();
        Assert.Equal(string.Empty, target.Text);
    }

    [Fact]
    public void BindingUsesFallbackForUnavailablePathAndTargetNullForResolvedNull()
    {
        var target = new WclTextBlock { DataContext = new NullableBindingData(null) };
        using var binding = WclBindingExpression.Bind(target, "Title",
            value => target.Text = value?.ToString() ?? "<null>",
            fallbackValue: "Fallback", hasFallbackValue: true,
            targetNullValue: "No title", hasTargetNullValue: true);

        Assert.Equal("No title", target.Text);
        target.DataContext = new object();
        Assert.Equal("Fallback", target.Text);
        target.DataContext = new NullableBindingData("Ready");
        Assert.Equal("Ready", target.Text);
        target.DataContext = null;
        Assert.Equal("Fallback", target.Text);
    }

    [Fact]
    public void RelativeSourceBindingReResolvesWhenTargetSubtreeIsReparented()
    {
        var firstGrid = new WclGrid { Opacity = 0.2 };
        var secondGrid = new WclGrid { Opacity = 0.8 };
        var panel = new TestPanel();
        var target = new WclTextBlock();
        panel.AddChild(target);
        _ = WclBindingExpression.BindRelativeSource(target, "Grid", 1, "Opacity",
            value => target.Text = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty);

        firstGrid.AddChild(panel);
        Assert.Equal("0.2", target.Text);
        firstGrid.Opacity = 0.4;
        Assert.Equal("0.4", target.Text);

        Assert.True(firstGrid.RemoveChild(panel));
        secondGrid.AddChild(panel);
        Assert.Equal("0.8", target.Text);
        firstGrid.Opacity = 0.6;
        Assert.Equal("0.8", target.Text);
        secondGrid.Opacity = 0.9;
        Assert.Equal("0.9", target.Text);
    }

    [Fact]
    public void NameScopeResolvesAndRejectsDuplicateNames()
    {
        var scope = new WclNameScope();
        var element = new FrameworkElement();

        scope.Register("Root", element);

        Assert.Same(element, scope.FindName("Root"));
        Assert.Null(scope.FindName("Missing"));
        var exception = Assert.Throws<WclTemplateValidationException>(() =>
            scope.Register("Root", new FrameworkElement()));
        Assert.Equal(WclRuntimeDiagnosticCodes.DuplicateTemplateName, exception.Diagnostic.Code);
        Assert.True(scope.Unregister("Root", element));
        Assert.Null(scope.FindName("Root"));
    }

    [Fact]
    public void FrameworkPropertiesUseDependencyPropertyStorageAndValidation()
    {
        var element = new FrameworkElement();

        Assert.True(double.IsNaN(element.Width));
        Assert.Equal(WclVisibility.Visible, element.Visibility);
        Assert.True(element.IsEnabled);
        Assert.Equal(1d, element.Opacity);

        element.Width = 240;
        element.Margin = new WclThickness(4, 8);
        element.Opacity = 0.5;
        element.Visibility = WclVisibility.Collapsed;

        Assert.Equal(240, element.GetValue(FrameworkElement.WidthProperty));
        Assert.Equal(new WclThickness(4, 8, 4, 8), element.Margin);
        Assert.Throws<ArgumentException>(() => element.Width = -1);
        Assert.Throws<ArgumentException>(() => element.Opacity = 1.5);
        Assert.Throws<ArgumentException>(() => element.Margin = new WclThickness(-1));
        Assert.Throws<ArgumentException>(() => element.Margin = new WclThickness(double.NaN));
    }

    [Fact]
    public void MeasureAndArrangeUseFrameworkIndependentGeometry()
    {
        var element = new MeasuringElement { Width = 80 };

        element.Measure(new WclSize(100, 60));
        element.Arrange(new WclRect(10, 20, 100, 60));

        Assert.Equal(new WclSize(80, 30), element.DesiredSize);
        Assert.Equal(new WclRect(10, 20, 100, 60), element.LayoutSlot);
        Assert.Equal(new WclSize(80, 60), element.LastArrangeSize);
    }

    private sealed class TestPanel : WclPanel { }


    [Fact]
    public void StackPanelMeasuresAndArrangesVerticalChildrenWithSpacing()
    {
        var panel = new WclStackPanel { Spacing = 5 };
        var first = new FixedElement(20, 10);
        var second = new FixedElement(30, 15);
        panel.AddChild(first);
        panel.AddChild(second);

        panel.Measure(new WclSize(100, 100));
        panel.Arrange(new WclRect(2, 3, 100, 100));

        Assert.Equal(new WclSize(30, 30), panel.DesiredSize);
        Assert.Equal(new WclRect(2, 3, 100, 10), first.LayoutSlot);
        Assert.Equal(new WclRect(2, 18, 100, 15), second.LayoutSlot);
        Assert.Equal(new WclSize(100, 10), first.LastArrangeSize);
    }

    [Fact]
    public void StackPanelIgnoresCollapsedChildrenAndSupportsHorizontalOrientation()
    {
        var panel = new WclStackPanel { Orientation = WclOrientation.Horizontal, Spacing = 4 };
        var first = new FixedElement(10, 8);
        var collapsed = new FixedElement(100, 100) { Visibility = WclVisibility.Collapsed };
        var second = new FixedElement(20, 12);
        panel.AddChild(first);
        panel.AddChild(collapsed);
        panel.AddChild(second);

        panel.Measure(new WclSize(200, 50));
        panel.Arrange(new WclRect(0, 0, 200, 50));

        Assert.Equal(new WclSize(34, 12), panel.DesiredSize);
        Assert.Equal(new WclRect(0, 0, 10, 50), first.LayoutSlot);
        Assert.Equal(new WclRect(14, 0, 20, 50), second.LayoutSlot);
        Assert.Equal(WclSize.Zero, collapsed.DesiredSize);
    }

    [Fact]
    public void NestedGridAndStackPanelRemeasureAfterAvailableWidthChanges()
    {
        var grid = new WclGrid();
        grid.ColumnDefinitions.Add(new WclColumnDefinition(WclGridLength.Star()));
        var stack = new WclStackPanel { Orientation = WclOrientation.Vertical, Spacing = 4 };
        var first = new FixedElement(30, 10);
        var second = new FixedElement(60, 12);
        stack.AddChild(first);
        stack.AddChild(second);
        grid.AddChild(stack);

        grid.Measure(new WclSize(240, 100));
        grid.Arrange(new WclRect(0, 0, 240, 100));
        Assert.Equal(240, stack.LayoutSlot.Width);
        Assert.Equal(new WclRect(0, 14, 240, 12), second.LayoutSlot);

        grid.Measure(new WclSize(90, 50));
        grid.Arrange(new WclRect(0, 0, 90, 50));
        Assert.Equal(90, stack.LayoutSlot.Width);
        Assert.Equal(new WclRect(0, 14, 90, 12), second.LayoutSlot);
        Assert.True(grid.IsMeasureValid);
        Assert.True(stack.IsMeasureValid);
    }

    [Fact]
    public void FrameworkElementConsumesMarginAndAppliesAlignment()
    {
        var element = new FixedElement(20, 10)
        {
            Margin = new WclThickness(5, 2),
            HorizontalAlignment = WclHorizontalAlignment.Center,
            VerticalAlignment = WclVerticalAlignment.Bottom
        };

        element.Measure(new WclSize(100, 50));
        element.Arrange(new WclRect(0, 0, 100, 50));

        Assert.Equal(new WclSize(30, 14), element.DesiredSize);
        Assert.Equal(new WclRect(40, 38, 20, 10), element.ArrangedRect);
    }


    [Fact]
    public void StackPanelArrangesChildrenInsideItsAlignedContentRectangle()
    {
        var panel = new WclStackPanel
        {
            Margin = new WclThickness(5),
            HorizontalAlignment = WclHorizontalAlignment.Center,
            VerticalAlignment = WclVerticalAlignment.Center
        };
        var child = new FixedElement(10, 10);
        panel.AddChild(child);

        panel.Measure(new WclSize(100, 100));
        panel.Arrange(new WclRect(0, 0, 100, 100));

        Assert.Equal(new WclRect(45, 45, 10, 10), panel.ArrangedRect);
        Assert.Equal(new WclRect(45, 45, 10, 10), child.LayoutSlot);
    }

    private sealed record BindingData(string Title);
    private sealed record NullableBindingData(string? Title);

    private sealed class FixedElement(double width, double height) : FrameworkElement
    {
        public WclSize LastArrangeSize { get; private set; }
        protected override WclSize MeasureOverride(WclSize availableSize) => new(width, height);
        protected override void ArrangeOverride(WclSize finalSize) => LastArrangeSize = finalSize;
    }

    private sealed class MeasuringElement : FrameworkElement
    {
        public WclSize LastArrangeSize { get; private set; }

        protected override WclSize MeasureOverride(WclSize availableSize) => new(90, 30);
        protected override void ArrangeOverride(WclSize finalSize) => LastArrangeSize = finalSize;
    }
}
