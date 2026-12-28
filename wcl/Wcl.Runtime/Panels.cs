namespace Wcl.Runtime;

/// <summary>Stack direction for <see cref="WclStackPanel"/>.</summary>
public enum WclOrientation
{
    /// <summary>Children are arranged from top to bottom.</summary>
    Vertical,
    /// <summary>Children are arranged from left to right.</summary>
    Horizontal
}

/// <summary>A framework-independent linear panel with WinUI-like stack semantics.</summary>
public sealed class WclStackPanel : WclPanel
{
    private WclOrientation _orientation;
    private double _spacing;

    /// <summary>Gets or sets the direction in which children are laid out.</summary>
    public WclOrientation Orientation
    {
        get => _orientation;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            _orientation = value;
        }
    }

    /// <summary>Gets or sets the non-negative gap inserted between participating children.</summary>
    public double Spacing
    {
        get => _spacing;
        set
        {
            if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            _spacing = value;
        }
    }

    /// <inheritdoc />
    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        var main = 0d;
        var cross = 0d;
        var visibleCount = 0;
        foreach (var child in Children.OfType<FrameworkElement>())
        {
            child.Measure(Orientation == WclOrientation.Vertical
                ? new WclSize(availableSize.Width, double.PositiveInfinity)
                : new WclSize(double.PositiveInfinity, availableSize.Height));
            if (child.Visibility == WclVisibility.Collapsed) continue;

            main += Orientation == WclOrientation.Vertical ? child.DesiredSize.Height : child.DesiredSize.Width;
            cross = Math.Max(cross, Orientation == WclOrientation.Vertical ? child.DesiredSize.Width : child.DesiredSize.Height);
            visibleCount++;
        }

        if (visibleCount > 1) main += Spacing * (visibleCount - 1);
        return Orientation == WclOrientation.Vertical ? new WclSize(cross, main) : new WclSize(main, cross);
    }

    /// <inheritdoc />
    protected override void ArrangeOverride(WclSize finalSize)
    {
        var offset = 0d;
        foreach (var child in Children.OfType<FrameworkElement>())
        {
            if (child.Visibility == WclVisibility.Collapsed)
            {
                child.Arrange(new WclRect(LayoutSlot.X, LayoutSlot.Y, 0, 0));
                continue;
            }

            var mainSize = Orientation == WclOrientation.Vertical ? child.DesiredSize.Height : child.DesiredSize.Width;
            var crossSize = Orientation == WclOrientation.Vertical ? finalSize.Width : finalSize.Height;
            var slot = Orientation == WclOrientation.Vertical
                ? new WclRect(LayoutSlot.X + Margin.Left, LayoutSlot.Y + Margin.Top + offset, crossSize, mainSize)
                : new WclRect(LayoutSlot.X + Margin.Left + offset, LayoutSlot.Y + Margin.Top, mainSize, crossSize);
            child.Arrange(slot);
            offset += mainSize + Spacing;
        }
    }
}
