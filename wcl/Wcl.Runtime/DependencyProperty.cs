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

    /// <summary>Value returned when no local value is set.</summary>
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
/// Base for WCL runtime objects. This initial implementation supports defaults and local
/// values only; precedence, inheritance, animation and binding value sources are deferred.
/// </summary>
public class DependencyObject
{
    private readonly Dictionary<object, object?> _localValues = new();

    /// <summary>Gets the local value or the metadata default.</summary>
    public T GetValue<T>(DependencyProperty<T> property)
    {
        ValidateTarget(property);
        return _localValues.TryGetValue(property, out var value)
            ? (T)value!
            : property.Metadata.DefaultValue;
    }

    /// <summary>Validates and stores a local property value.</summary>
    public void SetValue<T>(DependencyProperty<T> property, T value)
    {
        ValidateTarget(property);
        if (property.Metadata.ValidateValue is not null && !property.Metadata.ValidateValue(value))
            throw new ArgumentException($"Value is invalid for dependency property '{property.Name}'.", nameof(value));

        var oldValue = GetValue(property);
        if (EqualityComparer<T>.Default.Equals(oldValue, value))
        {
            _localValues[property] = value;
            return;
        }

        _localValues[property] = value;
        property.Metadata.PropertyChanged?.Invoke(this, oldValue, value);
    }

    /// <summary>Removes the local value and restores the metadata default.</summary>
    public void ClearValue<T>(DependencyProperty<T> property)
    {
        ValidateTarget(property);
        if (!_localValues.Remove(property, out var oldObject))
            return;

        var oldValue = (T)oldObject!;
        var newValue = property.Metadata.DefaultValue;
        if (!EqualityComparer<T>.Default.Equals(oldValue, newValue))
            property.Metadata.PropertyChanged?.Invoke(this, oldValue, newValue);
    }

    /// <summary>Returns whether this object currently has a local value for the property.</summary>
    public bool HasLocalValue<T>(DependencyProperty<T> property)
    {
        ValidateTarget(property);
        return _localValues.ContainsKey(property);
    }

    private void ValidateTarget<T>(DependencyProperty<T> property)
    {
        ArgumentNullException.ThrowIfNull(property);
        if (!property.IsAttached && !property.OwnerType.IsInstanceOfType(this))
            throw new InvalidOperationException(
                $"Dependency property '{property.OwnerType.Name}.{property.Name}' cannot be used on '{GetType().Name}'.");
    }
}
