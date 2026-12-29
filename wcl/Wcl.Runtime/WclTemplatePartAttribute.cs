namespace Wcl.Runtime;

/// <summary>Declares a named visual part expected by a WCL control's ControlTemplate.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
public sealed class WclTemplatePartAttribute : Attribute
{
    /// <summary>Declares a template part contract.</summary>
    /// <param name="name">The exact, ordinal name assigned to the element in the template.</param>
    /// <param name="type">The required runtime UIElement type or a base type it may derive from.</param>
    public WclTemplatePartAttribute(string name, Type type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(type);
        if (!typeof(UIElement).IsAssignableFrom(type))
            throw new ArgumentException("A template part type must derive from UIElement.", nameof(type));

        Name = name;
        Type = type;
    }

    /// <summary>Gets the exact name expected in the template namescope.</summary>
    public string Name { get; }

    /// <summary>Gets the required UIElement type.</summary>
    public Type Type { get; }

    /// <summary>Gets or sets whether absence of this part is a validation issue.</summary>
    public bool IsRequired { get; set; }
}

/// <summary>Identifies why a template-part contract did not validate.</summary>
public enum WclTemplatePartValidationIssueKind
{
    /// <summary>A required named part was not found.</summary>
    MissingRequired,
    /// <summary>The named part exists but is not assignable to the declared type.</summary>
    TypeMismatch
}

/// <summary>A non-fatal validation issue found while applying a ControlTemplate.</summary>
public sealed record WclTemplatePartValidationIssue(
    string Name,
    Type ExpectedType,
    Type? ActualType,
    WclTemplatePartValidationIssueKind Kind)
{
    /// <summary>Gets a human-readable description of the validation issue.</summary>
    public string Message => Kind switch
    {
        WclTemplatePartValidationIssueKind.MissingRequired =>
            $"Required template part '{Name}' was not found (expected '{ExpectedType.Name}').",
        WclTemplatePartValidationIssueKind.TypeMismatch =>
            $"Template part '{Name}' has type '{ActualType?.Name}', but '{ExpectedType.Name}' is required.",
        _ => $"Template part '{Name}' did not satisfy its contract."
    };
}
