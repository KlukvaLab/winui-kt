namespace Wcl.IR;

/// <summary>One-based XML source coordinates. A zero line indicates unavailable information.</summary>
public readonly record struct WclSourceLocation(int Line, int Column)
{
    public static WclSourceLocation Unknown => new(0, 0);

    public override string ToString() =>
        Line > 0 ? $"line {Line}, column {Column}" : "unknown source location";
}

/// <summary>A regular XAML attribute retained as a string until the backend converts it.</summary>
public sealed record WclProperty(
    string Name,
    string NamespaceUri,
    string Value,
    WclSourceLocation Source);

/// <summary>A XAML event attribute (for example Click="OnClick").</summary>
public sealed record WclEvent(
    string Name,
    string HandlerName,
    WclSourceLocation Source);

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

public class WclException : Exception
{
    public WclException(
        string message,
        WclSourceLocation location,
        Exception? innerException = null)
        : base(location.Line > 0 ? $"{message} ({location})" : message, innerException)
    {
        Location = location;
    }

    public WclSourceLocation Location { get; }
}
