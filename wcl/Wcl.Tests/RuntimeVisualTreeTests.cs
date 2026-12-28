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
    public void NameScopeResolvesAndRejectsDuplicateNames()
    {
        var scope = new WclNameScope();
        var element = new FrameworkElement();

        scope.Register("Root", element);

        Assert.Same(element, scope.FindName("Root"));
        Assert.Null(scope.FindName("Missing"));
        Assert.Throws<InvalidOperationException>(() => scope.Register("Root", new FrameworkElement()));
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

    private sealed class MeasuringElement : FrameworkElement
    {
        public WclSize LastArrangeSize { get; private set; }

        protected override WclSize MeasureOverride(WclSize availableSize) => new(90, 30);
        protected override void ArrangeOverride(WclSize finalSize) => LastArrangeSize = finalSize;
    }
}
