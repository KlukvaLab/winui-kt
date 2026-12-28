using Avalonia;
using Avalonia.Controls;
using Wcl.Runtime;

namespace Wcl.Avalonia;

/// <summary>
/// Avalonia host for a WCL-owned layout tree. Native Avalonia controls provide leaf
/// measurement and rendering; WCL panels decide the geometry and cell placement.
/// </summary>
public sealed class WclAvaloniaPresenter : Panel
{
    private readonly WclPanel _runtimeRoot;

    internal WclAvaloniaPresenter(WclPanel runtimeRoot, IReadOnlyList<WclAvaloniaElementProxy> elements)
    {
        _runtimeRoot = runtimeRoot ?? throw new ArgumentNullException(nameof(runtimeRoot));
        _runtimeRoot.LayoutInvalidated += OnRuntimeLayoutInvalidated;
        foreach (var element in elements)
            Children.Add(element.NativeControl);
    }

    /// <summary>Gets the backend-neutral layout root rendered by this presenter.</summary>
    public WclPanel RuntimeRoot => _runtimeRoot;

    private void OnRuntimeLayoutInvalidated(object? sender, WclLayoutInvalidatedEventArgs args)
    {
        if (args.Kind == WclLayoutInvalidationKind.Measure)
            InvalidateMeasure();
        else
            InvalidateArrange();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _runtimeRoot.Measure(new WclSize(availableSize.Width, availableSize.Height));
        return new Size(_runtimeRoot.DesiredSize.Width, _runtimeRoot.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _runtimeRoot.Arrange(new WclRect(0, 0, finalSize.Width, finalSize.Height));
        return finalSize;
    }
}

internal sealed class WclAvaloniaElementProxy(Control nativeControl) : FrameworkElement
{
    public Control NativeControl { get; } = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize)
    {
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));
    }
}
