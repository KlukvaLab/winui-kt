namespace Wcl.Runtime;

/// <summary>Theme used for resource lookup and inherited framework-element appearance.</summary>
public enum WclTheme
{
    /// <summary>Inherit the theme from the visual parent; a root defaults to Light.</summary>
    Default,
    /// <summary>Light theme.</summary>
    Light,
    /// <summary>Dark theme.</summary>
    Dark,
    /// <summary>High-contrast theme.</summary>
    HighContrast
}

/// <summary>Describes a change to an element's effective theme.</summary>
public sealed class WclThemeChangedEventArgs(WclTheme oldTheme, WclTheme newTheme) : EventArgs
{
    public WclTheme OldTheme { get; } = oldTheme;
    public WclTheme NewTheme { get; } = newTheme;
}

/// <summary>Theme inheritance and lookup behavior shared by framework elements.</summary>
public partial class FrameworkElement
{
    private WclTheme _requestedTheme = WclTheme.Default;
    private WclTheme _lastActualTheme = WclTheme.Light;
    private FrameworkElement? _themeParent;

    /// <summary>Raised when this element's effective theme changes.</summary>
    public event EventHandler<WclThemeChangedEventArgs>? ActualThemeChanged;

    /// <summary>Gets or sets the local theme override. Default inherits from the visual parent.</summary>
    public WclTheme RequestedTheme
    {
        get => _requestedTheme;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (_requestedTheme == value) return;
            _requestedTheme = value;
            NotifyActualThemeChanged();
        }
    }

    /// <summary>Gets the effective theme, inherited from the visual parent or Light at the root.</summary>
    public WclTheme ActualTheme =>
        _requestedTheme != WclTheme.Default ? _requestedTheme : _themeParent?.ActualTheme ?? WclTheme.Light;

    internal void OnThemeVisualParentChanged()
    {
        if (_themeParent is not null) _themeParent.ActualThemeChanged -= OnThemeParentChanged;
        _themeParent = Parent as FrameworkElement;
        if (_themeParent is not null) _themeParent.ActualThemeChanged += OnThemeParentChanged;
        NotifyActualThemeChanged();
    }

    private void OnThemeParentChanged(object? sender, WclThemeChangedEventArgs args) => NotifyActualThemeChanged();

    private void NotifyActualThemeChanged()
    {
        var current = ActualTheme;
        if (_lastActualTheme == current) return;
        var old = _lastActualTheme;
        _lastActualTheme = current;
        ActualThemeChanged?.Invoke(this, new WclThemeChangedEventArgs(old, current));
    }
}
