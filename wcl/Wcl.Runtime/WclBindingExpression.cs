using System.ComponentModel;
using System.Reflection;

namespace Wcl.Runtime;

/// <summary>Marks a public model property as accessible to bindings from untrusted WCL documents.</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class WclBindingAccessibleAttribute : Attribute { }

/// <summary>A binding to a restricted public property path and an explicit WCL source.</summary>
public sealed class WclBindingExpression : IDisposable
{
    private const int MaximumPathLength = 2_048;
    private const int MaximumPathSegments = 32;
    private readonly FrameworkElement _target;
    private readonly string[] _segments;
    private readonly Action<object?> _apply;
    private readonly Func<object?> _sourceResolver;
    private readonly WclNameScope? _nameScope;
    private readonly bool _trackVisualTree;
    private readonly object? _fallbackValue;
    private readonly bool _hasFallbackValue;
    private readonly object? _targetNullValue;
    private readonly bool _hasTargetNullValue;
    private readonly bool _twoWay;
    private readonly string? _twoWayTargetPropertyName;
    private readonly bool _oneTime;
    private readonly Func<PropertyInfo, bool>? _propertyAccessPolicy;
    private readonly List<SourceSubscription?> _subscriptions = new();
    private bool _disposed;

    private WclBindingExpression(FrameworkElement target, string path, Action<object?> apply,
        Func<object?> sourceResolver, WclNameScope? nameScope = null, bool trackVisualTree = false,
        object? fallbackValue = null, bool hasFallbackValue = false, object? targetNullValue = null, bool hasTargetNullValue = false, bool twoWay = false, bool oneTime = false, string? twoWayTargetPropertyName = null, Func<PropertyInfo, bool>? propertyAccessPolicy = null)
    {
        _target = target;
        Path = path;
        _segments = path.Split('.');
        _apply = apply;
        _sourceResolver = sourceResolver;
        _nameScope = nameScope;
        _trackVisualTree = trackVisualTree;
        _fallbackValue = fallbackValue;
        _hasFallbackValue = hasFallbackValue;
        _targetNullValue = targetNullValue;
        _hasTargetNullValue = hasTargetNullValue;
        _twoWay = twoWay;
        _twoWayTargetPropertyName = twoWayTargetPropertyName ?? (target is WclTextBox ? nameof(WclTextBox.Text) : null);
        _oneTime = oneTime;
        _propertyAccessPolicy = propertyAccessPolicy;
        if (twoWay && oneTime)
            throw new ArgumentException("OneTime and TwoWay binding modes are mutually exclusive.");
        if (ReferenceEquals(sourceResolver, null)) throw new ArgumentNullException(nameof(sourceResolver));
        if (twoWay && string.IsNullOrWhiteSpace(_twoWayTargetPropertyName))
            throw new ArgumentException("TwoWay binding requires an explicit target property name.", nameof(twoWayTargetPropertyName));

        try
        {
            if (!_oneTime)
            {
                if (nameScope is not null) nameScope.Changed += OnSourceScopeChanged;
                if (trackVisualTree) target.VisualTreeChanged += OnVisualTreeChanged;
                if (nameScope is null && !trackVisualTree) target.DataContextChanged += OnDataContextChanged;
                RefreshPath();
            }
            else
            {
                ApplyOneTimeSnapshot();
            }

            if (_twoWay)
                target.BindingTargetValueChanged += OnTargetValueChanged;
        }
        catch
        {
            // Construction can fail while reading a source property or applying the
            // initial value. Do not leave external subscriptions on an expression
            // that will never be registered with its target.
            Dispose();
            throw;
        }
    }

    /// <summary>Gets the normalized property path used by this expression.</summary>
    public string Path { get; }

    /// <summary>Creates a binding to the target's effective DataContext.</summary>
    public static WclBindingExpression Bind(FrameworkElement target, string path, Action<object?> apply,
        object? fallbackValue = null, bool hasFallbackValue = false, object? targetNullValue = null, bool hasTargetNullValue = false, bool twoWay = false, bool oneTime = false, string? twoWayTargetPropertyName = null, Func<PropertyInfo, bool>? propertyAccessPolicy = null)
    {
        ValidateArguments(target, path, apply);
        var expression = new WclBindingExpression(target, path, apply, () => target.DataContext, fallbackValue: fallbackValue, hasFallbackValue: hasFallbackValue, targetNullValue: targetNullValue, hasTargetNullValue: hasTargetNullValue, twoWay: twoWay, oneTime: oneTime, twoWayTargetPropertyName: twoWayTargetPropertyName, propertyAccessPolicy: propertyAccessPolicy);
        target.RegisterBinding(expression);
        return expression;
    }

    /// <summary>Creates a binding to an element resolved in the supplied namescope.</summary>
    public static WclBindingExpression BindElementName(FrameworkElement target, WclNameScope scope,
        string elementName, string path, Action<object?> apply,
        object? fallbackValue = null, bool hasFallbackValue = false, object? targetNullValue = null, bool hasTargetNullValue = false, bool twoWay = false, bool oneTime = false, string? twoWayTargetPropertyName = null, Func<PropertyInfo, bool>? propertyAccessPolicy = null)
    {
        ValidateArguments(target, path, apply);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentException.ThrowIfNullOrWhiteSpace(elementName);
        var expression = new WclBindingExpression(target, path, apply, () => scope.FindName(elementName), scope, fallbackValue: fallbackValue, hasFallbackValue: hasFallbackValue, targetNullValue: targetNullValue, hasTargetNullValue: hasTargetNullValue, twoWay: twoWay, oneTime: oneTime, twoWayTargetPropertyName: twoWayTargetPropertyName, propertyAccessPolicy: propertyAccessPolicy);
        target.RegisterBinding(expression);
        return expression;
    }

    /// <summary>Creates a binding to the requested ancestor in the visual tree.</summary>
    public static WclBindingExpression BindRelativeSource(FrameworkElement target, string ancestorType,
        int ancestorLevel, string path, Action<object?> apply,
        object? fallbackValue = null, bool hasFallbackValue = false, object? targetNullValue = null, bool hasTargetNullValue = false, bool twoWay = false, bool oneTime = false, string? twoWayTargetPropertyName = null, Func<PropertyInfo, bool>? propertyAccessPolicy = null)
    {
        ValidateArguments(target, path, apply);
        ArgumentException.ThrowIfNullOrWhiteSpace(ancestorType);
        if (ancestorLevel < 1) throw new ArgumentOutOfRangeException(nameof(ancestorLevel));
        var expression = new WclBindingExpression(target, path, apply,
            () => FindAncestor(target, ancestorType, ancestorLevel), trackVisualTree: true, fallbackValue: fallbackValue, hasFallbackValue: hasFallbackValue, targetNullValue: targetNullValue, hasTargetNullValue: hasTargetNullValue, twoWay: twoWay, oneTime: oneTime, twoWayTargetPropertyName: twoWayTargetPropertyName, propertyAccessPolicy: propertyAccessPolicy);
        target.RegisterBinding(expression);
        return expression;
    }

    /// <summary>Releases all source and target subscriptions.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _target.DataContextChanged -= OnDataContextChanged;
        if (_twoWay) _target.BindingTargetValueChanged -= OnTargetValueChanged;
        if (_nameScope is not null) _nameScope.Changed -= OnSourceScopeChanged;
        if (_trackVisualTree) _target.VisualTreeChanged -= OnVisualTreeChanged;
        ClearSubscriptions();
        _target.UnregisterBinding(this);
    }

    private static void ValidateArguments(FrameworkElement target, string path, Action<object?> apply)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(apply);
        if (path.Length > MaximumPathLength || !IsValidPath(path))
            throw new ArgumentException("Binding paths must contain at most 32 dot-separated public property names and 2048 characters.", nameof(path));
    }

    private static bool IsValidPath(string path)
    {
        var segments = path.Split('.');
        return segments.Length <= MaximumPathSegments && segments.All(segment =>
            segment.Length > 0 && (char.IsLetter(segment[0]) || segment[0] == '_') &&
            segment.Skip(1).All(c => char.IsLetterOrDigit(c) || c == '_'));
    }

    private static PropertyInfo? FindReadableProperty(Type type, string name)
    {
        var property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
        return property?.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0
            ? property
            : null;
    }

    private bool IsPropertyAllowed(PropertyInfo property)
    {
        if (_propertyAccessPolicy is null) return true;
        try
        {
            return _propertyAccessPolicy(property);
        }
        catch (Exception)
        {
            // Access policies are supplied by callers. A failing policy must fail closed.
            return false;
        }
    }

    private PropertyInfo? FindAllowedReadableProperty(Type type, string name)
    {
        var property = FindReadableProperty(type, name);
        return property is not null && IsPropertyAllowed(property) ? property : null;
    }

    private static object? FindAncestor(FrameworkElement target, string ancestorType, int level)
    {
        for (UIElement? current = target.Parent; current is not null; current = current.Parent)
        {
            if (!MatchesAncestorType(current, ancestorType)) continue;
            if (--level == 0) return current;
        }
        return null;
    }

    private static bool MatchesAncestorType(UIElement element, string requested)
    {
        var name = requested[(requested.LastIndexOf('.') + 1)..];
        return name switch
        {
            "Grid" => element is WclGrid,
            "StackPanel" => element is WclStackPanel,
            "Border" => element is WclBorder,
            "TextBlock" => element is WclTextBlock,
            "TextBox" => element is WclTextBox,
            "Button" => element is WclButton,
            "ContentPresenter" => element is WclContentPresenter,
            "FrameworkElement" => element is FrameworkElement,
            "UIElement" => element is UIElement,
            _ => string.Equals(element.GetType().Name, name, StringComparison.Ordinal)
        };
    }

    private void OnTargetValueChanged(object? sender, WclBindingTargetValueChangedEventArgs args)
    {
        if (_disposed || !string.Equals(args.PropertyName, _twoWayTargetPropertyName, StringComparison.Ordinal))
            return;

        try
        {
            object? current = _sourceResolver();
            if (current is null) return;
            for (var index = 0; index < _segments.Length - 1; index++)
            {
                var property = FindAllowedReadableProperty(current.GetType(), _segments[index]);
                if (property is null) return;
                current = property.GetValue(current);
                if (current is null) return;
            }

            var finalProperty = current.GetType().GetProperty(_segments[^1], BindingFlags.Instance | BindingFlags.Public);
            if (finalProperty?.SetMethod is not { IsPublic: true } || finalProperty.GetIndexParameters().Length != 0 || !IsPropertyAllowed(finalProperty)) return;
            if (!TryConvertSourceValue(args.Value, finalProperty.PropertyType, out var value)) return;
            var existingValue = finalProperty.GetValue(current);
            if (!Equals(existingValue, value)) finalProperty.SetValue(current, value);
        }
        catch (Exception)
        {
            // Application model getters/setters are executable code. A failing model
            // must not escape through a UI input event or destabilize the dispatcher.
        }
    }

    private static bool TryConvertSourceValue(object? value, Type targetType, out object? result)
    {
        var nullableType = Nullable.GetUnderlyingType(targetType);
        var effectiveType = nullableType ?? targetType;
        if (nullableType is not null && value is string emptyText && string.IsNullOrWhiteSpace(emptyText))
        {
            result = null;
            return true;
        }
        if (value is null)
        {
            result = null;
            return !targetType.IsValueType || nullableType is not null;
        }
        if (effectiveType.IsInstanceOfType(value))
        {
            result = value;
            return true;
        }
        if (effectiveType == typeof(object))
        {
            result = value;
            return true;
        }
        try
        {
            if (effectiveType.IsEnum)
                result = value is string text
                    ? Enum.Parse(effectiveType, text, ignoreCase: true)
                    : Enum.ToObject(effectiveType, value);
            else
                result = Convert.ChangeType(value, effectiveType, System.Globalization.CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            result = null;
            return false;
        }
    }

    private void OnDataContextChanged(object? sender, WclDataContextChangedEventArgs args) => RefreshPath();
    private void OnSourceScopeChanged(object? sender, EventArgs args) => RefreshPath();
    private void OnVisualTreeChanged(object? sender, EventArgs args) => RefreshPath();

    private void OnSourcePropertyChanged(int index, PropertyChangedEventArgs args)
    {
        if (_disposed) return;
        if (!string.IsNullOrEmpty(args.PropertyName) &&
            !string.Equals(args.PropertyName, _segments[index], StringComparison.Ordinal)) return;
        RefreshPath(index);
    }

    private void RefreshPath(int changedSegment = 0)
    {
        if (_disposed) return;
        ClearSubscriptionsFrom(changedSegment);
        object? value;
        try
        {
            object? current = changedSegment == 0 ? _sourceResolver() : GetValueAt(changedSegment - 1);
            if (current is null) { ApplyFallback(); return; }
            for (var index = changedSegment; index < _segments.Length; index++)
            {
                if (current is null) { ApplyFallback(); return; }
                var property = FindAllowedReadableProperty(current.GetType(), _segments[index]);
                if (property is null) { ApplyFallback(); return; }

                // Check the requested member before attaching to the current object.
                // Custom event accessors are executable application code too; a denied
                // path must not be able to trigger them as a side effect.
                EnsureSubscriptionSlot(index);
                if (current is INotifyPropertyChanged notifying)
                {
                    var segmentIndex = index;
                    PropertyChangedEventHandler handler = (_, args) => OnSourcePropertyChanged(segmentIndex, args);
                    _subscriptions[index] = SourceSubscription.ForNotify(notifying, handler);
                    notifying.PropertyChanged += handler;
                }
                else if (current is FrameworkElement frameworkElement)
                {
                    var segmentIndex = index;
                    EventHandler handler = (_, _) => RefreshPath(segmentIndex);
                    frameworkElement.StateChanged += handler;
                    EventHandler<WclDataContextChangedEventArgs> dataContextHandler = (_, _) => RefreshPath(segmentIndex);
                    _subscriptions[index] = SourceSubscription.ForFramework(frameworkElement, handler, dataContextHandler);
                    frameworkElement.DataContextChanged += dataContextHandler;
                }
                if (_twoWay && index == _segments.Length - 1 && property.SetMethod is not { IsPublic: true })
                    throw new InvalidOperationException($"TwoWay binding path '{Path}' must end in a public writable property.");
                current = property.GetValue(current);
            }
            value = current is null && _hasTargetNullValue ? _targetNullValue : current;
        }
        catch (InvalidOperationException exception) when (exception.Message.StartsWith("TwoWay binding path", StringComparison.Ordinal))
        {
            ClearSubscriptionsFrom(changedSegment);
            throw;
        }
        catch (Exception)
        {
            ClearSubscriptionsFrom(changedSegment);
            ApplyFallback();
            return;
        }
        // Applying to the target is application-controlled and deliberately remains
        // observable to the caller; only source reflection failures are contained.
        _apply(value);
    }

    private void ApplyOneTimeSnapshot()
    {
        object? value;
        try
        {
            object? current = _sourceResolver();
            if (current is null) { ApplyFallback(); return; }
            for (var index = 0; index < _segments.Length; index++)
            {
                if (current is null) { ApplyFallback(); return; }
                var property = FindAllowedReadableProperty(current.GetType(), _segments[index]);
                if (property is null) { ApplyFallback(); return; }
                current = property.GetValue(current);
                if (current is null && index < _segments.Length - 1) { ApplyFallback(); return; }
            }
            value = current is null && _hasTargetNullValue ? _targetNullValue : current;
        }
        catch (Exception)
        {
            ApplyFallback();
            return;
        }
        _apply(value);
    }

    private void ApplyFallback() => _apply(_hasFallbackValue ? _fallbackValue : null);

    private object? GetValueAt(int segmentIndex)
    {
        object? current = _sourceResolver();
        for (var index = 0; index <= segmentIndex && current is not null; index++)
        {
            var property = FindAllowedReadableProperty(current.GetType(), _segments[index]);
            if (property is null) return null;
            current = property.GetValue(current);
        }
        return current;
    }

    private void EnsureSubscriptionSlot(int index)
    { while (_subscriptions.Count <= index) _subscriptions.Add(null); }

    private void ClearSubscriptionsFrom(int index)
    {
        for (var i = index; i < _subscriptions.Count; i++)
        {
            var subscription = _subscriptions[i];
            _subscriptions[i] = null;
            try
            {
                subscription?.Dispose();
            }
            catch
            {
                // Event accessors belong to application objects and may throw. Continue
                // releasing later path segments so one faulty source cannot prevent the
                // rest of the binding lifecycle from being cleaned up.
            }
        }
    }

    private void ClearSubscriptions()
    { ClearSubscriptionsFrom(0); _subscriptions.Clear(); }

    private sealed class SourceSubscription : IDisposable
    {
        private readonly INotifyPropertyChanged? _notifying;
        private readonly PropertyChangedEventHandler? _propertyHandler;
        private readonly FrameworkElement? _framework;
        private readonly EventHandler? _stateHandler;
        private readonly EventHandler<WclDataContextChangedEventArgs>? _dataContextHandler;
        private SourceSubscription(INotifyPropertyChanged source, PropertyChangedEventHandler handler)
        { _notifying = source; _propertyHandler = handler; }
        private SourceSubscription(FrameworkElement source, EventHandler handler,
            EventHandler<WclDataContextChangedEventArgs> dataContextHandler)
        { _framework = source; _stateHandler = handler; _dataContextHandler = dataContextHandler; }
        public static SourceSubscription ForNotify(INotifyPropertyChanged source, PropertyChangedEventHandler handler) => new(source, handler);
        public static SourceSubscription ForFramework(FrameworkElement source, EventHandler handler,
            EventHandler<WclDataContextChangedEventArgs> dataContextHandler) => new(source, handler, dataContextHandler);
        public void Dispose()
        {
            if (_notifying is not null && _propertyHandler is not null) _notifying.PropertyChanged -= _propertyHandler;
            if (_framework is not null && _stateHandler is not null) _framework.StateChanged -= _stateHandler;
            if (_framework is not null && _dataContextHandler is not null) _framework.DataContextChanged -= _dataContextHandler;
        }
    }
}
