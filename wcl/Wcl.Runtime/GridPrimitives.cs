namespace Wcl.Runtime;

/// <summary>Unit used by a WCL Grid track.</summary>
public enum WclGridUnitType
{
    /// <summary>Fixed effective-pixel size.</summary>
    Pixel,
    /// <summary>Size determined by content.</summary>
    Auto,
    /// <summary>Weighted share of remaining finite space.</summary>
    Star
}

/// <summary>A validated Grid track length independent of any UI backend.</summary>
public readonly record struct WclGridLength
{
    private WclGridLength(double value, WclGridUnitType unitType)
    {
        Value = value;
        UnitType = unitType;
    }

    /// <summary>Numeric pixel value or Star weight. Auto always reports zero.</summary>
    public double Value { get; }

    /// <summary>Track sizing mode.</summary>
    public WclGridUnitType UnitType { get; }

    /// <summary>Content-sized track.</summary>
    public static WclGridLength Auto => new(0, WclGridUnitType.Auto);

    /// <summary>Creates a fixed pixel track.</summary>
    public static WclGridLength Pixel(double value) => Create(value, WclGridUnitType.Pixel);

    /// <summary>Creates a weighted Star track; zero weight is retained for later WinUI-oracle validation.</summary>
    public static WclGridLength Star(double weight = 1) => Create(weight, WclGridUnitType.Star);

    private static WclGridLength Create(double value, WclGridUnitType unitType)
    {
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), "Grid length values must be finite and non-negative.");
        return new WclGridLength(value, unitType);
    }

    /// <inheritdoc />
    public override string ToString() => UnitType switch
    {
        WclGridUnitType.Auto => "Auto",
        WclGridUnitType.Pixel => Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        WclGridUnitType.Star => $"{Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}*",
        _ => throw new InvalidOperationException("Unknown Grid unit type.")
    };
}

/// <summary>Base definition for a row or column track.</summary>
public abstract class WclGridDefinition
{
    /// <summary>Creates a definition with the supplied initial length.</summary>
    protected WclGridDefinition(WclGridLength length) => Length = length;

    /// <summary>Gets or sets the declared track length.</summary>
    private WclGridLength _length;
    internal object? Owner { get; set; }
    /// <summary>Gets the size assigned by the most recent successful Grid Arrange.</summary>
    public double ActualSize { get; private set; }
    internal void SetActualSize(double value) => ActualSize = value;

    /// <summary>Gets or sets the declared track length and invalidates its owning Grid on change.</summary>
    public WclGridLength Length
    {
        get => _length;
        set
        {
            if (!Enum.IsDefined(value.UnitType) || !double.IsFinite(value.Value) || value.Value < 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_length == value) return;
            _length = value;
            if (Owner is WclGridDefinitionCollection<WclRowDefinition> rows) rows.NotifyChanged();
            else if (Owner is WclGridDefinitionCollection<WclColumnDefinition> columns) columns.NotifyChanged();
        }
    }
}

/// <summary>Defines one row in a WCL Grid.</summary>
public sealed class WclRowDefinition : WclGridDefinition
{
    /// <summary>Creates a row with Star sizing by default.</summary>
    public WclRowDefinition() : this(WclGridLength.Star()) { }

    /// <summary>Creates a row with the supplied height.</summary>
    public WclRowDefinition(WclGridLength height) : base(height) { }

    /// <summary>Gets or sets the row height.</summary>
    public WclGridLength Height { get => Length; set => Length = value; }
    /// <summary>Gets the calculated row height after Arrange.</summary>
    public double ActualHeight => ActualSize;
}

/// <summary>Defines one column in a WCL Grid.</summary>
public sealed class WclColumnDefinition : WclGridDefinition
{
    /// <summary>Creates a column with Star sizing by default.</summary>
    public WclColumnDefinition() : this(WclGridLength.Star()) { }

    /// <summary>Creates a column with the supplied width.</summary>
    public WclColumnDefinition(WclGridLength width) : base(width) { }

    /// <summary>Gets or sets the column width.</summary>
    public WclGridLength Width { get => Length; set => Length = value; }
    /// <summary>Gets the calculated column width after Arrange.</summary>
    public double ActualWidth => ActualSize;
}

/// <summary>Attached placement properties interpreted by a parent Grid.</summary>
public sealed class WclGridProperties : DependencyObject
{
    private WclGridProperties() { }
    /// <summary>Identifies the zero-based row index attached property.</summary>
    public static readonly DependencyProperty<int> RowProperty = RegisterIndex("Row", 0);
    /// <summary>Identifies the zero-based column index attached property.</summary>
    public static readonly DependencyProperty<int> ColumnProperty = RegisterIndex("Column", 0);
    /// <summary>Identifies the positive row span attached property.</summary>
    public static readonly DependencyProperty<int> RowSpanProperty = RegisterSpan("RowSpan", 1);
    /// <summary>Identifies the positive column span attached property.</summary>
    public static readonly DependencyProperty<int> ColumnSpanProperty = RegisterSpan("ColumnSpan", 1);

    private static void OnPlacementChanged(DependencyObject target, int oldValue, int newValue)
    {
        if (target is UIElement element) element.InvalidateMeasure();
    }

    private static DependencyProperty<int> RegisterIndex(string name, int defaultValue) =>
        DependencyProperty<int>.RegisterAttached<WclGridProperties>(
            name, new PropertyMetadata<int>(defaultValue, value => value >= 0, OnPlacementChanged));

    private static DependencyProperty<int> RegisterSpan(string name, int defaultValue) =>
        DependencyProperty<int>.RegisterAttached<WclGridProperties>(
            name, new PropertyMetadata<int>(defaultValue, value => value > 0, OnPlacementChanged));
}
