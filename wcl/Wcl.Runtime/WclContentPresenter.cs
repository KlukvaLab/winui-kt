namespace Wcl.Runtime;

/// <summary>
/// Presents one visual content element without adding padding or control chrome.
/// Content ownership and child layout remain independent of the rendering backend.
/// </summary>
public class WclContentPresenter : FrameworkElement
{
    private UIElement? _content;

    /// <summary>Gets or replaces the single visual element being presented.</summary>
    public UIElement? Content
    {
        get => _content;
        set
        {
            ReplaceVisualChild(_content, value);
            _content = value;
        }
    }

    /// <inheritdoc />
    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        if (Content is not FrameworkElement child || child.Visibility == WclVisibility.Collapsed)
            return WclSize.Zero;

        child.Measure(availableSize);
        return child.DesiredSize;
    }

    /// <inheritdoc />
    protected override void ArrangeOverride(WclSize finalSize)
    {
        if (Content is not FrameworkElement child)
            return;

        child.Arrange(new WclRect(
            ArrangedRect.X,
            ArrangedRect.Y,
            finalSize.Width,
            finalSize.Height));
    }
}
