using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class RoutedEventTests
{
    [Fact]
    public void BubbleRouteVisitsSourceThenAncestors()
    {
        var routedEvent = WclRoutedEvent.Register<UIElement>("BubbleOrder", WclRoutingStrategy.Bubble);
        var root = new TestPanel();
        var middle = new TestPanel();
        var leaf = new TestPanel();
        root.AddChild(middle);
        middle.AddChild(leaf);
        var calls = new List<string>();
        root.AddHandler(routedEvent, (_, _) => calls.Add("root"));
        middle.AddHandler(routedEvent, (_, _) => calls.Add("middle"));
        leaf.AddHandler(routedEvent, (_, _) => calls.Add("leaf"));

        leaf.RaiseEvent(new WclRoutedEventArgs(routedEvent));

        Assert.Equal(new[] { "leaf", "middle", "root" }, calls);
    }

    [Fact]
    public void TunnelRouteVisitsAncestorsThenSource()
    {
        var routedEvent = WclRoutedEvent.Register<UIElement>("TunnelOrder", WclRoutingStrategy.Tunnel);
        var root = new TestPanel();
        var middle = new TestPanel();
        var leaf = new TestPanel();
        root.AddChild(middle);
        middle.AddChild(leaf);
        var calls = new List<string>();
        root.AddHandler(routedEvent, (_, _) => calls.Add("root"));
        middle.AddHandler(routedEvent, (_, _) => calls.Add("middle"));
        leaf.AddHandler(routedEvent, (_, _) => calls.Add("leaf"));

        leaf.RaiseEvent(new WclRoutedEventArgs(routedEvent));

        Assert.Equal(new[] { "root", "middle", "leaf" }, calls);
    }

    [Fact]
    public void HandledStopsOrdinaryHandlersButNotHandledEventsTooHandlers()
    {
        var routedEvent = WclRoutedEvent.Register<UIElement>("HandledRoute", WclRoutingStrategy.Bubble);
        var root = new TestPanel();
        var leaf = new TestPanel();
        root.AddChild(leaf);
        var calls = new List<string>();
        leaf.AddHandler(routedEvent, (_, args) =>
        {
            calls.Add("source");
            args.Handled = true;
        });
        root.AddHandler(routedEvent, (_, _) => calls.Add("ordinary"));
        root.AddHandler(routedEvent, (_, _) => calls.Add("handled-too"), handledEventsToo: true);

        leaf.RaiseEvent(new WclRoutedEventArgs(routedEvent));

        Assert.Equal(new[] { "source", "handled-too" }, calls);
    }

    [Fact]
    public void ClassHandlersRunBeforeInstanceHandlersAndMostDerivedFirst()
    {
        var routedEvent = WclRoutedEvent.Register<UIElement>("ClassHandlerOrder");
        var calls = new List<string>();
        routedEvent.RegisterClassHandler<FrameworkElement>((_, _) => calls.Add("framework"));
        routedEvent.RegisterClassHandler<TestPanel>((_, _) => calls.Add("panel"));
        var element = new TestPanel();
        element.AddHandler(routedEvent, (_, _) => calls.Add("instance"));

        element.RaiseEvent(new WclRoutedEventArgs(routedEvent));

        Assert.Equal(new[] { "panel", "framework", "instance" }, calls);
    }

    [Fact]
    public void DirectRouteDoesNotVisitParent()
    {
        var routedEvent = WclRoutedEvent.Register<UIElement>("DirectOnly", WclRoutingStrategy.Direct);
        var parent = new TestPanel();
        var child = new TestPanel();
        parent.AddChild(child);
        var calls = new List<string>();
        parent.AddHandler(routedEvent, (_, _) => calls.Add("parent"));
        child.AddHandler(routedEvent, (_, _) => calls.Add("child"));

        child.RaiseEvent(new WclRoutedEventArgs(routedEvent));

        Assert.Equal(new[] { "child" }, calls);
    }

    private sealed class TestPanel : WclPanel { }
}
