namespace Wcl.Runtime;

/// <summary>Live, typed DynamicResource expressions and their visual-scope subscriptions.</summary>
public partial class FrameworkElement
{
    private readonly List<IDynamicResourceExpression> _dynamicResourceExpressions = new();

    /// <summary>Creates a disposable expression that reapplies a resource when its value or scope changes.</summary>
    public IDisposable BindDynamicResource<T>(string key, Action<T> apply)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(apply);
        var expression = new WclDynamicResourceExpression<T>(this, key, apply);
        _dynamicResourceExpressions.Add(expression);
        RegisterBinding(expression);
        try
        {
            expression.RefreshScope();
            expression.Refresh(true);
            return expression;
        }
        catch
        {
            _dynamicResourceExpressions.Remove(expression);
            UnregisterBinding(expression);
            expression.Dispose();
            throw;
        }
    }

    private void OnWclResourceParentChanged() => RefreshDynamicResourceScopesRecursively(this);

    private static void RefreshDynamicResourceScopesRecursively(UIElement element)
    {
        if (element is FrameworkElement frameworkElement)
        {
            foreach (var expression in frameworkElement._dynamicResourceExpressions.ToArray())
                expression.RefreshScope();
        }

        foreach (var child in element.VisualChildren)
            RefreshDynamicResourceScopesRecursively(child);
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
            _owner = owner;
            _key = key;
            _apply = apply;
            _owner.ActualThemeChanged += OnThemeChanged;
        }

        public void RefreshScope()
        {
            if (_disposed) return;
            foreach (var dictionary in _observed) dictionary.Changed -= OnDictionaryChanged;
            _observed.Clear();
            for (UIElement? current = _owner; current is not null; current = current.Parent)
            {
                if (current is FrameworkElement element)
                {
                    _observed.Add(element.Resources);
                    element.Resources.Changed += OnDictionaryChanged;
                }
            }
            Refresh(false);
        }

        public void Refresh(bool requireValue)
        {
            if (_disposed) return;
            if (!_owner.TryFindResource(_key, out var raw))
            {
                if (requireValue || !_hasValue)
                    throw new KeyNotFoundException($"Dynamic resource '{_key}' was not found.");
                return;
            }
            if (raw is not T typed)
                throw new InvalidOperationException($"Dynamic resource '{_key}' has type {raw?.GetType().Name ?? "null"}; expected {typeof(T).Name}.");
            if (_hasValue && EqualityComparer<T>.Default.Equals(_lastValue!, typed)) return;
            _apply(typed);
            _lastValue = typed;
            _hasValue = true;
        }

        private void OnThemeChanged(object? sender, WclThemeChangedEventArgs args) => Refresh(false);
        private void OnDictionaryChanged(object? sender, EventArgs args) => Refresh(false);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _owner.ActualThemeChanged -= OnThemeChanged;
            foreach (var dictionary in _observed) dictionary.Changed -= OnDictionaryChanged;
            _observed.Clear();
            _owner._dynamicResourceExpressions.Remove(this);
            _owner.UnregisterBinding(this);
        }
    }
}
