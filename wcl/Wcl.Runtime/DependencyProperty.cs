namespace Wcl.Runtime;

/// <summary>Metadata shared by a dependency property, including its default and validation.</summary>
public sealed class PropertyMetadata<T>
{
    /// <summary>Creates immutable property metadata.</summary>
    public PropertyMetadata(
        T defaultValue = default!,
        Func<T, bool>? validateValue = null,
        Action<DependencyObject, T, T>? propertyChanged = null)
    {
        DefaultValue = defaultValue;
        ValidateValue = validateValue;
        PropertyChanged = propertyChanged;
        if (validateValue is not null && !validateValue(defaultValue))
            throw new ArgumentException("The default value does not pass property validation.", nameof(defaultValue));
    }

    /// <summary>Value returned when no value source is active.</summary>
    public T DefaultValue { get; }
    /// <summary>Optional predicate applied before a value is stored.</summary>
    public Func<T, bool>? ValidateValue { get; }
    /// <summary>Optional callback invoked after an effective value changes.</summary>
    public Action<DependencyObject, T, T>? PropertyChanged { get; }
}

/// <summary>A registered, typed property owned by a WCL DependencyObject type.</summary>
public sealed class DependencyProperty<T>
{
    internal DependencyProperty(
        string name,
        Type ownerType,
        PropertyMetadata<T> metadata,
        bool isAttached)
    {
        Name = name;
        OwnerType = ownerType;
        Metadata = metadata;
        IsAttached = isAttached;
    }

    /// <summary>Property name within its owner type.</summary>
    public string Name { get; }
    /// <summary>Type that registered this property.</summary>
    public Type OwnerType { get; }
    /// <summary>Default, validation, and change metadata.</summary>
    public PropertyMetadata<T> Metadata { get; }
    /// <summary>Whether this property may be stored on any DependencyObject.</summary>
    public bool IsAttached { get; }

    /// <summary>Registers a property that can be used on instances of its owner type.</summary>
    public static DependencyProperty<T> Register<TOwner>(
        string name,
        PropertyMetadata<T>? metadata = null)
        where TOwner : DependencyObject =>
        DependencyPropertyRegistry.Register<TOwner, T>(name, metadata ?? new PropertyMetadata<T>(), false);

    /// <summary>Registers an attached property that can be used on any DependencyObject.</summary>
    public static DependencyProperty<T> RegisterAttached<TOwner>(
        string name,
        PropertyMetadata<T>? metadata = null)
        where TOwner : DependencyObject =>
        DependencyPropertyRegistry.Register<TOwner, T>(name, metadata ?? new PropertyMetadata<T>(), true);
}

/// <summary>Central registration table. Property identity is the descriptor instance.</summary>
public static class DependencyPropertyRegistry
{
    private static readonly object Gate = new();
    private static readonly Dictionary<(Type Owner, string Name), object> Properties = new();

    internal static DependencyProperty<T> Register<TOwner, T>(
        string name,
        PropertyMetadata<T> metadata,
        bool isAttached)
        where TOwner : DependencyObject
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(metadata);

        lock (Gate)
        {
            var key = (typeof(TOwner), name);
            if (Properties.ContainsKey(key))
                throw new InvalidOperationException($"Dependency property '{typeof(TOwner).Name}.{name}' is already registered.");

            var property = new DependencyProperty<T>(name, typeof(TOwner), metadata, isAttached);
            Properties.Add(key, property);
            return property;
        }
    }
}

/// <summary>
/// Base for WCL runtime objects. Effective values currently resolve in this order:
/// visual-state overlays, local values, style values, then the metadata default. Inherited,
/// binding, and animation sources are not implemented yet. Instances are thread-affine:
/// callers must serialize all reads and writes on the owning UI thread.
/// </summary>
public class DependencyObject
{
    private readonly Dictionary<object, object?> _localValues = new();
    private readonly Dictionary<object, Dictionary<object, object?>> _styleValues = new();
    private readonly Dictionary<object, Dictionary<object, ValueEntry>> _visualStateValues = new();
    private long _valueSequence;

    /// <summary>Gets the effective value from the highest-priority active source.</summary>
    public T GetValue<T>(DependencyProperty<T> property)
    {
        ValidateTarget(property);
        if (_visualStateValues.TryGetValue(property, out var sources))
        {
            ValueEntry? winningEntry = null;
            foreach (var entry in sources.Values)
            {
                if (winningEntry is null || entry.Sequence > winningEntry.Sequence)
                    winningEntry = entry;
            }

            if (winningEntry is not null)
                return (T)winningEntry.Value!;
        }

        if (_localValues.TryGetValue(property, out var value))
            return (T)value!;
        if (_styleValues.TryGetValue(property, out var styles) && styles.Count > 0)
            return (T)styles.Values.Last()!;
        return property.Metadata.DefaultValue;
    }

    /// <summary>Validates and stores a local property value without replacing active visual-state values.</summary>
    public void SetValue<T>(DependencyProperty<T> property, T value)
    {
        ValidateAndValidateValue(property, value);
        var oldValue = GetValue(property);
        var hadLocalValue = _localValues.TryGetValue(property, out var previousLocalValue);
        _localValues[property] = value;
        try
        {
            NotifyIfEffectiveValueChanged(property, oldValue, GetValue(property));
        }
        catch
        {
            if (hadLocalValue) _localValues[property] = previousLocalValue;
            else _localValues.Remove(property);
            throw;
        }
    }

    /// <summary>Removes the local value and reveals the next active source or metadata default.</summary>
    public void ClearValue<T>(DependencyProperty<T> property)
    {
        ValidateTarget(property);
        var oldValue = GetValue(property);
        if (!_localValues.Remove(property, out var previousLocalValue))
            return;

        try
        {
            NotifyIfEffectiveValueChanged(property, oldValue, GetValue(property));
        }
        catch
        {
            _localValues[property] = previousLocalValue;
            throw;
        }
    }

    /// <summary>Sets a style value below local values and visual-state overlays.</summary>
    public void SetValueFromStyle<T>(DependencyProperty<T> property, object source, T value)
    {
        ValidateAndValidateValue(property, value);
        ArgumentNullException.ThrowIfNull(source);
        var oldValue = GetValue(property);
        if (!_styleValues.TryGetValue(property, out var styles))
            _styleValues.Add(property, styles = new Dictionary<object, object?>(ReferenceEqualityComparer.Instance));
        var hadPrevious = styles.TryGetValue(source, out var previous);
        styles[source] = value;
        try { NotifyIfEffectiveValueChanged(property, oldValue, GetValue(property)); }
        catch
        {
            if (hadPrevious) styles[source] = previous;
            else styles.Remove(source);
            if (styles.Count == 0) _styleValues.Remove(property);
            throw;
        }
    }

    /// <summary>Removes one style source and reveals a lower-precedence value.</summary>
    public bool ClearValueFromStyle<T>(DependencyProperty<T> property, object source)
    {
        ValidateTarget(property);
        ArgumentNullException.ThrowIfNull(source);
        if (!_styleValues.TryGetValue(property, out var styles) || !styles.ContainsKey(source)) return false;
        var oldValue = GetValue(property);
        var previous = styles[source];
        styles.Remove(source);
        if (styles.Count == 0) _styleValues.Remove(property);
        try { NotifyIfEffectiveValueChanged(property, oldValue, GetValue(property)); }
        catch
        {
            if (!_styleValues.TryGetValue(property, out styles))
                _styleValues.Add(property, styles = new Dictionary<object, object?>(ReferenceEqualityComparer.Instance));
            styles[source] = previous;
            throw;
        }
        return true;
    }

    /// <summary>Returns whether a style source currently contributes a value.</summary>
    public bool HasStyleValue<T>(DependencyProperty<T> property, object source)
    {
        ValidateTarget(property);
        ArgumentNullException.ThrowIfNull(source);
        return _styleValues.TryGetValue(property, out var styles) && styles.ContainsKey(source);
    }

    /// <summary>Returns whether this object currently has a local value for the property.</summary>
    public bool HasLocalValue<T>(DependencyProperty<T> property)
    {
        ValidateTarget(property);
        return _localValues.ContainsKey(property);
    }

    /// <summary>
    /// Sets a temporary visual-state value. The source token should be a stable object
    /// identifying the group that owns the value. Visual-state values override local values;
    /// the local value is retained and becomes effective again when the overlay is cleared.
    /// </summary>
    public void SetValueFromVisualState<T>(
        DependencyProperty<T> property,
        object source,
        T value)
    {
        ValidateAndValidateValue(property, value);
        ArgumentNullException.ThrowIfNull(source);

        var oldValue = GetValue(property);
        if (!_visualStateValues.TryGetValue(property, out var sources))
        {
            sources = new Dictionary<object, ValueEntry>(ReferenceEqualityComparer.Instance);
            _visualStateValues.Add(property, sources);
        }

        var hadPreviousValue = sources.TryGetValue(source, out var previousEntry);
        sources[source] = new ValueEntry(value, ++_valueSequence);
        try
        {
            NotifyIfEffectiveValueChanged(property, oldValue, GetValue(property));
        }
        catch
        {
            if (hadPreviousValue) sources[source] = previousEntry!;
            else sources.Remove(source);
            if (sources.Count == 0) _visualStateValues.Remove(property);
            throw;
        }
    }

    /// <summary>Removes one source's visual-state value and reveals the next effective value.</summary>
    public bool ClearValueFromVisualState<T>(DependencyProperty<T> property, object source)
    {
        ValidateTarget(property);
        ArgumentNullException.ThrowIfNull(source);
        if (!_visualStateValues.TryGetValue(property, out var sources) || !sources.ContainsKey(source))
            return false;

        var oldValue = GetValue(property);
        var previousEntry = sources[source];
        sources.Remove(source);
        if (sources.Count == 0)
            _visualStateValues.Remove(property);

        try
        {
            NotifyIfEffectiveValueChanged(property, oldValue, GetValue(property));
        }
        catch
        {
            if (!_visualStateValues.TryGetValue(property, out sources))
            {
                sources = new Dictionary<object, ValueEntry>(ReferenceEqualityComparer.Instance);
                _visualStateValues.Add(property, sources);
            }
            sources[source] = previousEntry;
            throw;
        }
        return true;
    }

    /// <summary>Returns whether the specified source currently contributes a visual-state value.</summary>
    public bool HasVisualStateValue<T>(DependencyProperty<T> property, object source)
    {
        ValidateTarget(property);
        ArgumentNullException.ThrowIfNull(source);
        return _visualStateValues.TryGetValue(property, out var sources) && sources.ContainsKey(source);
    }

    /// <summary>Captures one source's exact visual-state entry for a multi-property transition.</summary>
    internal object CaptureVisualStateValue<T>(DependencyProperty<T> property, object source)
    {
        ValidateTarget(property);
        ArgumentNullException.ThrowIfNull(source);

        ValueEntry? entry = null;
        if (_visualStateValues.TryGetValue(property, out var sources))
            sources.TryGetValue(source, out entry);
        return new VisualStateSourceSnapshot(entry);
    }

    /// <summary>
    /// Restores a previously captured source entry. The stored value is restored before
    /// notifying listeners, so a throwing rollback callback cannot corrupt the value layer.
    /// </summary>
    internal void RestoreVisualStateValue<T>(
        DependencyProperty<T> property,
        object source,
        object snapshot)
    {
        ValidateTarget(property);
        ArgumentNullException.ThrowIfNull(source);
        if (snapshot is not VisualStateSourceSnapshot typedSnapshot)
            throw new ArgumentException("The visual-state snapshot is invalid.", nameof(snapshot));

        var oldValue = GetValue(property);
        if (typedSnapshot.Entry is null)
        {
            if (_visualStateValues.TryGetValue(property, out var sources))
            {
                sources.Remove(source);
                if (sources.Count == 0)
                    _visualStateValues.Remove(property);
            }
        }
        else
        {
            if (!_visualStateValues.TryGetValue(property, out var sources))
            {
                sources = new Dictionary<object, ValueEntry>(ReferenceEqualityComparer.Instance);
                _visualStateValues.Add(property, sources);
            }
            sources[source] = typedSnapshot.Entry;
        }

        NotifyIfEffectiveValueChanged(property, oldValue, GetValue(property));
    }

    private void ValidateAndValidateValue<T>(DependencyProperty<T> property, T value)
    {
        ValidateTarget(property);
        if (property.Metadata.ValidateValue is not null && !property.Metadata.ValidateValue(value))
            throw new ArgumentException($"Value is invalid for dependency property '{property.Name}'.", nameof(value));
    }

    private void NotifyIfEffectiveValueChanged<T>(
        DependencyProperty<T> property,
        T oldValue,
        T newValue)
    {
        if (!EqualityComparer<T>.Default.Equals(oldValue, newValue))
            property.Metadata.PropertyChanged?.Invoke(this, oldValue, newValue);
    }

    private void ValidateTarget<T>(DependencyProperty<T> property)
    {
        ArgumentNullException.ThrowIfNull(property);
        if (!property.IsAttached && !property.OwnerType.IsInstanceOfType(this))
            throw new InvalidOperationException(
                $"Dependency property '{property.OwnerType.Name}.{property.Name}' cannot be used on '{GetType().Name}'.");
    }

    private sealed record ValueEntry(object? Value, long Sequence);
    private sealed record VisualStateSourceSnapshot(ValueEntry? Entry);
}
