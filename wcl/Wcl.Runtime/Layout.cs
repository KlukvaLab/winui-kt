namespace Wcl.Runtime;

/// <summary>A width/height pair used by the platform-independent layout contract.</summary>
public readonly record struct WclSize(double Width, double Height)
{
    /// <summary>A zero-by-zero size.</summary>
    public static WclSize Zero => new(0, 0);
}

/// <summary>A rectangle in WCL layout coordinates.</summary>
public readonly record struct WclRect(double X, double Y, double Width, double Height);

/// <summary>Base measure/arrange contract. Backend adapters translate these calls to their layout engine.</summary>
public partial class FrameworkElement
{
    /// <summary>Gets the most recently calculated desired size.</summary>
    public WclSize DesiredSize { get; private set; }

    /// <summary>Gets the most recently assigned layout slot.</summary>
    public WclRect LayoutSlot { get; private set; }

    /// <summary>Measures this element against an available size.</summary>
    public void Measure(WclSize availableSize)
    {
        ValidateConstraint(availableSize);
        var widthConstraint = double.IsNaN(Width) ? availableSize.Width : Math.Min(Width, availableSize.Width);
        var heightConstraint = double.IsNaN(Height) ? availableSize.Height : Math.Min(Height, availableSize.Height);
        var desired = MeasureOverride(new WclSize(widthConstraint, heightConstraint));
        if (!IsValidDesiredSize(desired))
            throw new InvalidOperationException("MeasureOverride returned an invalid desired size.");

        DesiredSize = new WclSize(
            Math.Min(Math.Max(desired.Width, double.IsNaN(Width) ? 0 : Width), widthConstraint),
            Math.Min(Math.Max(desired.Height, double.IsNaN(Height) ? 0 : Height), heightConstraint));
    }

    /// <summary>Arranges this element inside the supplied layout slot.</summary>
    public void Arrange(WclRect finalRect)
    {
        if (!double.IsFinite(finalRect.X) || !double.IsFinite(finalRect.Y) ||
            !double.IsFinite(finalRect.Width) || !double.IsFinite(finalRect.Height) ||
            finalRect.Width < 0 || finalRect.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(finalRect), "Layout slot coordinates and dimensions must be finite; dimensions cannot be negative.");

        var width = double.IsNaN(Width) ? finalRect.Width : Math.Min(Width, finalRect.Width);
        var height = double.IsNaN(Height) ? finalRect.Height : Math.Min(Height, finalRect.Height);
        ArrangeOverride(new WclSize(width, height));
        LayoutSlot = finalRect;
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

    private static bool IsValidDesiredSize(WclSize size) =>
        double.IsFinite(size.Width) && double.IsFinite(size.Height) && size.Width >= 0 && size.Height >= 0;
}
