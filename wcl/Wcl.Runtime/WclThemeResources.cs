namespace Wcl.Runtime;

public enum WclThemeVariant { Default, Light, Dark, HighContrast }

public partial class FrameworkElement
{
    private WclThemeVariant? _requestedThemeVariant;
    private WclThemeVariant _lastEffectiveThemeVariant = WclThemeVariant.Light;
    private FrameworkElement? _themeParent;
    private readonly List<IDynamicResourceExpression> _dynamicResourceExpressions = new();

    public event EventHandler? EffectiveThemeChanged;

    public WclThemeVariant? RequestedThemeVariant
    {
        get => _requestedThemeVariant;
        set
        {
            if (value is { } theme && !Enum.IsDefined(theme)) throw new ArgumentOutOfRangeException(nameof(value));
            var oldTheme = EffectiveThemeVariant;
            _requestedThemeVariant = value;
            NotifyEffectiveThemeChanged(oldTheme);
        }
    }

    public WclThemeVariant EffectiveThemeVariant => _requestedThemeVariant ?? _themeParent?.EffectiveThemeVariant ?? WclThemeVariant.Light;

    public IDisposable BindDynamicResource<T>(string key, Action<T> apply)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(apply);
        var expression = new WclDynamicResourceExpression<T>(this, key, apply);
        _dynamicResourceExpressions.Add(expression);
        RegisterBinding(expression);
        try { expression.RefreshScope(); expression.Refresh(true); return expression; }
        catch { _dynamicResourceExpressions.Remove(expression); UnregisterBinding(expression); expression.Dispose(); throw; }
    }

    private void OnWclResourceParentChanged(WclThemeVariant oldTheme)
    {
        if (_themeParent is not null) _themeParent.EffectiveThemeChanged -= OnThemeParentChanged;
        _themeParent = Parent as FrameworkElement;
        if (_themeParent is not null) _themeParent.EffectiveThemeChanged += OnThemeParentChanged;
        NotifyEffectiveThemeChanged(oldTheme);
        RefreshDynamicResourceScopesRecursively(this);
    }

    private void RefreshDynamicResourceScopesRecursively(UIElement element)
    {
        if (element is FrameworkElement frameworkElement)
        {
            foreach (var expression in frameworkElement._dynamicResourceExpressions.ToArray())
                expression.RefreshScope();
        }

        foreach (var child in element.VisualChildren)
            RefreshDynamicResourceScopesRecursively(child);
    }

    private void OnThemeParentChanged(object? sender, EventArgs args) => NotifyEffectiveThemeChanged(_lastEffectiveThemeVariant);

    private void NotifyEffectiveThemeChanged(WclThemeVariant oldTheme)
    {
        var current = EffectiveThemeVariant;
        if (oldTheme == current) return;
        _lastEffectiveThemeVariant = current;
        EffectiveThemeChanged?.Invoke(this, EventArgs.Empty);
        foreach (var expression in _dynamicResourceExpressions.ToArray()) expression.Refresh(false);
    }

    private interface IDynamicResourceExpression : IDisposable
    {
        void RefreshScope();
        void Refresh(bool requireValue);
    }

    private sealed class WclDynamicResourceExpression<T> : IDynamicResourceExpression
    {
        private readonly FrameworkElement _owner;
        private readonly string _key;
        private readonly Action<T> _apply;
        private readonly List<WclResourceDictionary> _observed = new();
        private bool _hasValue;
        private T? _lastValue;
        private bool _disposed;

        public WclDynamicResourceExpression(FrameworkElement owner, string key, Action<T> apply)
        {
            _owner = owner; _key = key; _apply = apply;
            _owner.EffectiveThemeChanged += OnThemeChanged;
        }

        public void RefreshScope()
        {
            if (_disposed) return;
            foreach (var dictionary in _observed) dictionary.Changed -= OnDictionaryChanged;
            _observed.Clear();
            for (UIElement? current = _owner; current is not null; current = current.Parent)
                if (current is FrameworkElement element) { _observed.Add(element.Resources); element.Resources.Changed += OnDictionaryChanged; }
            Refresh(false);
        }

        public void Refresh(bool requireValue)
        {
            if (_disposed) return;
            if (!_owner.TryFindResource(_key, out var raw))
            {
                if (requireValue || !_hasValue) throw new KeyNotFoundException($"Dynamic resource {_key} was not found.");
                return;
            }
            if (raw is not T typed) throw new InvalidOperationException($"Dynamic resource {_key} has type {raw?.GetType().Name ?? "null"}; expected {typeof(T).Name}.");
            if (_hasValue && EqualityComparer<T>.Default.Equals(_lastValue!, typed)) return;
            _apply(typed);
            _lastValue = typed;
            _hasValue = true;
        }

        private void OnThemeChanged(object? sender, EventArgs args) => Refresh(false);
        private void OnDictionaryChanged(object? sender, EventArgs args) => Refresh(false);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _owner.EffectiveThemeChanged -= OnThemeChanged;
            foreach (var dictionary in _observed) dictionary.Changed -= OnDictionaryChanged;
            _observed.Clear();
            _owner._dynamicResourceExpressions.Remove(this);
            _owner.UnregisterBinding(this);
        }
    }
}
