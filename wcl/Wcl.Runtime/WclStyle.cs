namespace Wcl.Runtime;

/// <summary>A validated, backend-neutral style containing a fixed set of literal setters.</summary>
public sealed class WclStyle
{
    private readonly IReadOnlyList<WclStyleSetter> _setters;

    public WclStyle(string targetType, IEnumerable<WclStyleSetter> setters, int sourceLine = 0, int sourceColumn = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetType);
        ArgumentNullException.ThrowIfNull(setters);
        TargetType = targetType;
        SourceLine = sourceLine;
        SourceColumn = sourceColumn;
        _setters = Array.AsReadOnly(setters.ToArray());
        if (_setters.Select(setter => setter.PropertyName).Distinct(StringComparer.Ordinal).Count() != _setters.Count)
            throw new ArgumentException("A style cannot set the same property more than once.", nameof(setters));
    }

    public string TargetType { get; }
    public int SourceLine { get; }
    public int SourceColumn { get; }
    public IReadOnlyList<WclStyleSetter> Setters => _setters;
}

/// <summary>A literal style setter retained without activating XAML or CLR types.</summary>
public sealed record WclStyleSetter(string PropertyName, object Value, int SourceLine = 0, int SourceColumn = 0);
