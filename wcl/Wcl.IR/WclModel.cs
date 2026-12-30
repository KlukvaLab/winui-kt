namespace Wcl.IR;

/// <summary>One-based XML source coordinates. A zero line indicates unavailable information.</summary>
public readonly record struct WclSourceLocation(int Line, int Column)
{
    /// <summary>Location used when the parser cannot provide source coordinates.</summary>
    public static WclSourceLocation Unknown => new(0, 0);

    /// <summary>Formats the location for diagnostic messages.</summary>
    public override string ToString() =>
        Line > 0 ? $"line {Line}, column {Column}" : "unknown source location";
}

/// <summary>A regular XAML attribute retained as a string until the backend converts it.</summary>
public sealed record WclProperty(
    string Name,
    string NamespaceUri,
    string Value,
    WclSourceLocation Source)
{
    /// <summary>Gets a parsed StaticResource reference, without resolving or activating it.</summary>
    public WclStaticResourceReference? StaticResourceReference { get; init; }
    public WclDynamicResourceReference? DynamicResourceReference { get; init; }
    public WclBindingReference? BindingReference { get; init; }
    public WclTemplateBindingReference? TemplateBindingReference { get; init; }
}

/// <summary>Supported binding update direction.</summary>
public enum WclBindingMode { OneTime, OneWay, TwoWay }

/// <summary>A restricted data-only Binding path.</summary>
public sealed record WclBindingReference(string Path)
{
    public WclBindingMode Mode { get; init; } = WclBindingMode.OneWay;
    public string? ElementName { get; init; }
    public string? AncestorType { get; init; }
    public int AncestorLevel { get; init; } = 1;
    public string? FallbackValue { get; init; }
    public bool HasFallbackValue { get; init; }
    public string? TargetNullValue { get; init; }
    public bool HasTargetNullValue { get; init; }
}

/// <summary>A restricted TemplateBinding reference to a templated control property.</summary>
public sealed record WclTemplateBindingReference(string Path);

/// <summary>A data-only reference to a resource key in the current XAML scope.</summary>
public sealed record WclStaticResourceReference(string Key);

/// <summary>A data-only live resource reference in the current XAML scope.</summary>
public sealed record WclDynamicResourceReference(string Key);

/// <summary>A XAML event attribute (for example Click="OnClick").</summary>
public sealed record WclEvent(
    string Name,
    string HandlerName,
    WclSourceLocation Source);

/// <summary>Property-element syntax and its contained collection items.</summary>
public sealed record WclDataTemplateDefinition(IReadOnlyList<WclElement> VisualRoots, WclSourceLocation Source)
{
    /// <summary>Gets the sole root when the template contains exactly one visual element.</summary>
    public WclElement VisualRoot => VisualRoots.Count == 1
        ? VisualRoots[0]
        : throw new InvalidOperationException("The data template has multiple visual roots.");
}

/// <summary>A restricted ControlTemplate definition with one visual root.</summary>
public sealed record WclControlTemplateDefinition(WclElement VisualRoot, WclSourceLocation Source);

/// <summary>Data-only Style declaration with an explicit XAML target type.</summary>
public sealed record WclStyleDefinition(
    string TargetType,
    IReadOnlyList<WclStyleSetterDefinition> Setters,
    WclSourceLocation Source);

/// <summary>Data-only literal Style Setter declaration.</summary>
public sealed record WclStyleSetterDefinition(string Property, string Value, WclSourceLocation Source);

/// <summary>Data-only definition of VisualStateManager.VisualStateGroups.</summary>
public sealed record WclVisualStateGroupsDefinition(
    IReadOnlyList<WclVisualStateGroupDefinition> Groups,
    WclSourceLocation Source);

public sealed record WclVisualStateGroupDefinition(
    string Name,
    IReadOnlyList<WclVisualStateDefinition> States,
    WclSourceLocation Source)
{
    /// <summary>Optional generated duration applied to opacity setters in this group.</summary>
    public TimeSpan? GeneratedDuration { get; init; }
}

public sealed record WclVisualStateDefinition(
    string Name,
    IReadOnlyList<WclVisualStateSetterDefinition> Setters,
    WclSourceLocation Source);

public sealed record WclVisualStateSetterDefinition(
    string Target,
    string Value,
    WclSourceLocation Source);

/// <summary>Backend-neutral GridView column declaration used by ListView.View.</summary>
public sealed record WclGridViewColumnDefinition(string Header, string DisplayMemberPath, double? Width, WclSourceLocation Source);

/// <summary>Backend-neutral GridView declaration.</summary>
public sealed record WclGridViewDefinition(IReadOnlyList<WclGridViewColumnDefinition> Columns, WclSourceLocation Source);

public sealed record WclPropertyElement(
    string OwnerType,
    string Name,
    IReadOnlyList<WclElement> Items,
    WclSourceLocation Source)
{
    public WclDataTemplateDefinition? DataTemplate { get; init; }
    public WclControlTemplateDefinition? ControlTemplate { get; init; }
    public WclVisualStateGroupsDefinition? VisualStateGroups { get; init; }
    public WclGridViewDefinition? GridView { get; init; }
}

/// <summary>
/// Platform-independent visual node. It contains no Avalonia or WinUI runtime objects.
/// Properties and events preserve source order for deterministic diagnostics.
/// </summary>
public sealed record WclElement(
    string TypeName,
    string NamespaceUri,
    string? Name,
    IReadOnlyList<WclProperty> Properties,
    IReadOnlyList<WclEvent> Events,
    IReadOnlyList<WclElement> Children,
    WclSourceLocation Source)
{
    /// <summary>Gets property-element syntax such as Grid.RowDefinitions, separate from visual children.</summary>
    public IReadOnlyList<WclPropertyElement> PropertyElements { get; init; } = Array.Empty<WclPropertyElement>();

    /// <summary>Gets attached visual-state groups declared on this element, if any.</summary>
    public WclVisualStateGroupsDefinition? VisualStateGroups { get; init; }

    /// <summary>Gets the x:Key assigned when this element is declared inside a resource dictionary.</summary>
    public string? ResourceKey { get; init; }

    /// <summary>Gets the parsed style declaration when this element is a Style resource.</summary>
    public WclStyleDefinition? StyleDefinition { get; init; }

    /// <summary>Finds the first regular or attached property with the specified stored name.</summary>
    public WclProperty? FindProperty(string name) =>
        Properties.FirstOrDefault(property =>
            string.Equals(property.Name, name, StringComparison.Ordinal));
}

/// <summary>
/// Parsed document and its original source. Retaining source text allows the Designer
/// to correlate IR edits with the authored document instead of editing rendered controls.
/// </summary>
public sealed record WclDocument(
    WclElement Root,
    string SourcePath,
    string SourceText);

/// <summary>An exception associated with a source location in a WCL document.</summary>
public class WclException : Exception
{
    /// <summary>Creates a source-aware WCL exception.</summary>
    public WclException(
        string message,
        WclSourceLocation location,
        Exception? innerException = null)
        : base(location.Line > 0 ? $"{message} ({location})" : message, innerException)
    {
        Location = location;
    }

    /// <summary>Gets the source location associated with the error.</summary>
    public WclSourceLocation Location { get; }
}
