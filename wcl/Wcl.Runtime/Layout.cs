namespace Wcl.Runtime;

/// <summary>A width/height pair used by the platform-independent layout contract.</summary>
public readonly record struct WclSize(double Width, double Height)
{
    /// <summary>A zero-by-zero size.</summary>
    public static WclSize Zero => new(0, 0);
}

/// <summary>A rectangle in WCL layout coordinates.</summary>
public readonly record struct WclRect(double X, double Y, double Width, double Height);

/// <summary>The layout phase invalidated by a visual-tree change.</summary>
public enum WclLayoutInvalidationKind
{
    /// <summary>Only the final geometry must be recalculated.</summary>
    Arrange,
    /// <summary>Desired sizes and final geometry must be recalculated.</summary>
    Measure
}

/// <summary>Describes a WCL layout invalidation notification.</summary>
public sealed class WclLayoutInvalidatedEventArgs(WclLayoutInvalidationKind kind) : EventArgs
{
    /// <summary>Gets the invalidated layout phase.</summary>
    public WclLayoutInvalidationKind Kind { get; } = kind;
}

/// <summary>Base measure/arrange contract. Backend adapters translate these calls to their layout engine.</summary>
public partial class FrameworkElement
{
    /// <summary>Gets the most recently calculated desired size.</summary>
    public WclSize DesiredSize { get; private set; }

    /// <summary>Gets the outer slot assigned by the parent panel.</summary>
    public WclRect LayoutSlot { get; private set; }

    /// <summary>Gets the content rectangle after margin and alignment have been applied.</summary>
    public WclRect ArrangedRect { get; private set; }

    /// <summary>Whether the most recent Measure result is current.</summary>
    public bool IsMeasureValid { get; private set; }

    /// <summary>Whether the most recent Arrange result is current.</summary>
    public bool IsArrangeValid { get; private set; }

    internal void MarkMeasureInvalid()
    {
        IsMeasureValid = false;
        IsArrangeValid = false;
    }

    internal void MarkArrangeInvalid() => IsArrangeValid = false;

    /// <summary>Measures this element against an available size.</summary>
    public void Measure(WclSize availableSize)
    {
        ValidateConstraint(availableSize);
        if (Visibility == WclVisibility.Collapsed)
        {
            DesiredSize = WclSize.Zero;
            IsMeasureValid = true;
            IsArrangeValid = false;
            return;
        }

        var margin = Margin;
        var availableWidth = SubtractFinite(availableSize.Width, margin.Left + margin.Right);
        var availableHeight = SubtractFinite(availableSize.Height, margin.Top + margin.Bottom);
        var widthConstraint = double.IsNaN(Width) ? availableWidth : Math.Min(Width, availableWidth);
        var heightConstraint = double.IsNaN(Height) ? availableHeight : Math.Min(Height, availableHeight);
        var desired = MeasureOverride(new WclSize(widthConstraint, heightConstraint));
        if (!IsValidDesiredSize(desired))
            throw new InvalidOperationException("MeasureOverride returned an invalid desired size.");

        var desiredWidth = Math.Min(Math.Max(desired.Width, double.IsNaN(Width) ? 0 : Width), widthConstraint) + margin.Left + margin.Right;
        var desiredHeight = Math.Min(Math.Max(desired.Height, double.IsNaN(Height) ? 0 : Height), heightConstraint) + margin.Top + margin.Bottom;
        DesiredSize = new WclSize(desiredWidth, desiredHeight);
        IsMeasureValid = true;
        IsArrangeValid = false;
    }

    /// <summary>Arranges this element inside the supplied layout slot.</summary>
    public void Arrange(WclRect finalRect)
    {
        if (!double.IsFinite(finalRect.X) || !double.IsFinite(finalRect.Y) ||
            !double.IsFinite(finalRect.Width) || !double.IsFinite(finalRect.Height) ||
            finalRect.Width < 0 || finalRect.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(finalRect), "Layout slot coordinates and dimensions must be finite; dimensions cannot be negative.");

        if (!IsMeasureValid)
            Measure(new WclSize(finalRect.Width, finalRect.Height));

        LayoutSlot = finalRect;
        if (Visibility == WclVisibility.Collapsed)
        {
            ArrangedRect = new WclRect(finalRect.X, finalRect.Y, 0, 0);
            ArrangeOverride(WclSize.Zero);
            IsArrangeValid = true;
            return;
        }

        var margin = Margin;
        var availableWidth = Math.Max(0, finalRect.Width - margin.Left - margin.Right);
        var availableHeight = Math.Max(0, finalRect.Height - margin.Top - margin.Bottom);
        var desiredWidth = Math.Max(0, DesiredSize.Width - margin.Left - margin.Right);
        var desiredHeight = Math.Max(0, DesiredSize.Height - margin.Top - margin.Bottom);
        var width = ResolveAlignedSize(availableWidth, desiredWidth, Width, HorizontalAlignment == WclHorizontalAlignment.Stretch);
        var height = ResolveAlignedSize(availableHeight, desiredHeight, Height, VerticalAlignment == WclVerticalAlignment.Stretch);
        var x = finalRect.X + margin.Left + AlignmentOffset(availableWidth - width, HorizontalAlignment);
        var y = finalRect.Y + margin.Top + AlignmentOffset(availableHeight - height, VerticalAlignment);
        ArrangedRect = new WclRect(x, y, width, height);
        ArrangeOverride(new WclSize(width, height));
        IsArrangeValid = true;
    }

    /// <summary>Calculates the desired size for the supplied constraint.</summary>
    protected virtual WclSize MeasureOverride(WclSize availableSize) => WclSize.Zero;

    /// <summary>Arranges visual children within the supplied final size.</summary>
    protected virtual void ArrangeOverride(WclSize finalSize) { }

    private static void ValidateConstraint(WclSize size)
    {
        static bool IsValid(double value) =>
            value >= 0 && !double.IsNaN(value) && !double.IsNegativeInfinity(value);
        if (!IsValid(size.Width) || !IsValid(size.Height))
            throw new ArgumentOutOfRangeException(nameof(size), "Measure constraints must be non-negative and cannot be NaN or negative infinity.");
    }

    private static double SubtractFinite(double value, double amount) =>
        double.IsPositiveInfinity(value) ? value : Math.Max(0, value - amount);

    private static double ResolveAlignedSize(double available, double desired, double explicitSize, bool stretch) =>
        !double.IsNaN(explicitSize) ? Math.Min(explicitSize, available) :
        stretch ? available : Math.Min(desired, available);

    private static double AlignmentOffset(double remaining, WclHorizontalAlignment alignment) => alignment switch
    {
        WclHorizontalAlignment.Center => remaining / 2,
        WclHorizontalAlignment.Right => remaining,
        _ => 0
    };

    private static double AlignmentOffset(double remaining, WclVerticalAlignment alignment) => alignment switch
    {
        WclVerticalAlignment.Center => remaining / 2,
        WclVerticalAlignment.Bottom => remaining,
        _ => 0
    };

    private static bool IsValidDesiredSize(WclSize size) =>
        double.IsFinite(size.Width) && double.IsFinite(size.Height) && size.Width >= 0 && size.Height >= 0;
}
