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

    /// <summary>Converts this validation issue to the common runtime diagnostic shape.</summary>
    public WclRuntimeDiagnostic ToDiagnostic() => new(
        Kind == WclTemplatePartValidationIssueKind.MissingRequired
            ? WclRuntimeDiagnosticCodes.MissingRequiredTemplatePart
            : WclRuntimeDiagnosticCodes.TemplatePartTypeMismatch,
        WclDiagnosticSeverity.Warning,
        Message,
        Name);
}


/// <summary>Severity of a non-fatal or fatal WCL runtime diagnostic.</summary>
public enum WclDiagnosticSeverity
{
    /// <summary>Informational diagnostic; behavior remains valid.</summary>
    Info,
    /// <summary>Potentially incorrect or incomplete behavior that does not prevent use.</summary>
    Warning,
    /// <summary>Invalid runtime configuration that cannot be used safely.</summary>
    Error
}

/// <summary>A stable, machine-readable diagnostic produced by the WCL runtime.</summary>
/// <param name="Code">Stable diagnostic identifier, suitable for filtering and tests.</param>
/// <param name="Severity">Diagnostic severity.</param>
/// <param name="Message">Human-readable explanation.</param>
/// <param name="Subject">Optional logical subject, such as a template part name.</param>
public sealed record WclRuntimeDiagnostic(
    string Code,
    WclDiagnosticSeverity Severity,
    string Message,
    string? Subject = null);

/// <summary>Stable diagnostic codes emitted by WCL Runtime.</summary>
public static class WclRuntimeDiagnosticCodes
{
    /// <summary>A required template part was not found.</summary>
    public const string MissingRequiredTemplatePart = "WCLTPL001";
    /// <summary>A template part did not match its declared runtime type.</summary>
    public const string TemplatePartTypeMismatch = "WCLTPL002";
    /// <summary>A template visual tree contains duplicate element names.</summary>
    public const string DuplicateTemplateName = "WCLTPL003";
    /// <summary>A template factory returned no visual root.</summary>
    public const string MissingTemplateRoot = "WCLTPL004";
}


/// <summary>Thrown when a programmatic ControlTemplate violates a runtime template invariant.</summary>
public sealed class WclTemplateValidationException : InvalidOperationException
{
    /// <summary>Creates a template validation exception with its stable diagnostic.</summary>
    public WclTemplateValidationException(WclRuntimeDiagnostic diagnostic, Exception? innerException = null)
        : base(diagnostic?.Message ?? throw new ArgumentNullException(nameof(diagnostic)), innerException)
    {
        if (diagnostic.Severity != WclDiagnosticSeverity.Error)
            throw new ArgumentException("A template validation exception requires an Error diagnostic.", nameof(diagnostic));
        Diagnostic = diagnostic;
    }

    /// <summary>Gets the machine-readable diagnostic associated with this exception.</summary>
    public WclRuntimeDiagnostic Diagnostic { get; }
}
