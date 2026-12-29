using System.Runtime.CompilerServices;

namespace Wcl.Runtime;

/// <summary>A named visual state with optional dependency-property setters.</summary>
public sealed class WclVisualState
{
    private readonly List<WclVisualStateSetter> _setters = new();
    private readonly IReadOnlyList<WclVisualStateSetter> _readOnlySetters;

    public WclVisualState(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        _readOnlySetters = _setters.AsReadOnly();
    }

    public string Name { get; }
    public IReadOnlyList<WclVisualStateSetter> Setters => _readOnlySetters;

    public void AddSetter(WclVisualStateSetter setter)
    {
        ArgumentNullException.ThrowIfNull(setter);
        _setters.Add(setter);
    }
}

/// <summary>A typed, allow-listed setter targeting a named element in the active template.</summary>
public sealed class WclVisualStateSetter
{
    private readonly Type _targetType;
    private readonly Action<UIElement, object, object> _validateAndApply;
    private readonly Action<UIElement, object> _clear;

    private WclVisualStateSetter(
        string targetName,
        Type targetType,
        Action<UIElement, object, object> validateAndApply,
        Action<UIElement, object> clear)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetName);
        TargetName = targetName;
        _targetType = targetType;
        _validateAndApply = validateAndApply;
        _clear = clear;
    }

    public string TargetName { get; }

    /// <summary>Creates a setter whose target type and dependency property are fixed at construction.</summary>
    public static WclVisualStateSetter Create<TTarget, TValue>(
        string targetName,
        DependencyProperty<TValue> property,
        TValue value)
        where TTarget : UIElement
    {
        ArgumentNullException.ThrowIfNull(property);
        if (!property.IsAttached && !property.OwnerType.IsAssignableFrom(typeof(TTarget)))
            throw new ArgumentException(
                $"Dependency property '{property.OwnerType.Name}.{property.Name}' is not valid for '{typeof(TTarget).Name}'.",
                nameof(property));

        return new WclVisualStateSetter(
            targetName,
            typeof(TTarget),
            (element, source, boxedValue) =>
            {
                if (element is not TTarget target)
                    throw new InvalidOperationException(
                        $"Visual-state target '{targetName}' must be a '{typeof(TTarget).Name}', not '{element.GetType().Name}'.");
                if (boxedValue is not TValue typedValue && boxedValue is not null)
                    throw new InvalidOperationException($"Setter value for '{property.Name}' has an invalid type.");
                var valueToSet = (TValue)boxedValue;
                if (property.Metadata.ValidateValue is not null && !property.Metadata.ValidateValue(valueToSet))
                    throw new ArgumentException($"Value is invalid for dependency property '{property.Name}'.");
                target.SetValueFromVisualState(property, source, valueToSet);
            },
            (element, source) =>
            {
                if (element is TTarget target)
                    target.ClearValueFromVisualState(property, source);
            });
    }

    internal void Validate(UIElement target, object value)
    {
        if (!_targetType.IsInstanceOfType(target))
            throw new InvalidOperationException(
                $"Visual-state target '{TargetName}' must be a '{_targetType.Name}', not '{target.GetType().Name}'.");
        // Validation is performed by the typed apply delegate before it mutates the property.
        // The delegate is not invoked during the separate preflight pass.
        if (value is null)
            throw new InvalidOperationException($"Visual-state setter for '{TargetName}' has a null value.");
    }

    internal void Apply(UIElement target, object source, object value) =>
        _validateAndApply(target, source, value);

    internal void Clear(UIElement target, object source) => _clear(target, source);
}

/// <summary>A mutually-exclusive collection of visual states with one optional current state.</summary>
public sealed class WclVisualStateGroup
{
    private readonly List<WclVisualState> _states = new();
    private readonly IReadOnlyList<WclVisualState> _readOnlyStates;
    private readonly Dictionary<WclVisualState, List<(UIElement Target, WclVisualStateSetter Setter)>> _applied = new();

    public WclVisualStateGroup(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        _readOnlyStates = _states.AsReadOnly();
    }

    public string Name { get; }
    public IReadOnlyList<WclVisualState> States => _readOnlyStates;
    public WclVisualState? CurrentState { get; private set; }

    public void AddState(WclVisualState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (_states.Any(existing => string.Equals(existing.Name, state.Name, StringComparison.Ordinal)))
            throw new InvalidOperationException($"Visual state '{state.Name}' is already present in group '{Name}'.");
        _states.Add(state);
    }

    internal void SetCurrentState(WclVisualState state, WclControl control)
    {
        if (!_states.Contains(state))
            throw new InvalidOperationException("The state does not belong to this group.");
        if (ReferenceEquals(CurrentState, state))
            return;

        var root = control.PresentedContent ??
            throw new InvalidOperationException("The control has no instantiated template root.");

        var resolved = new List<(UIElement Target, WclVisualStateSetter Setter)>();
        foreach (var setter in state.Setters)
        {
            var target = WclVisualStateManager.FindNamedElement(root, setter.TargetName) ??
                throw new InvalidOperationException($"Visual-state target '{setter.TargetName}' was not found.");
            setter.Validate(target, WclVisualStateManager.GetSetterValue(setter));
            resolved.Add((target, setter));
        }

        // All target names and target types are checked before the old state is removed.
        if (CurrentState is not null && _applied.TryGetValue(CurrentState, out var previous))
        {
            foreach (var item in previous)
                item.Setter.Clear(item.Target, this);
            _applied.Remove(CurrentState);
        }

        foreach (var item in resolved)
            item.Setter.Apply(item.Target, this, WclVisualStateManager.GetSetterValue(item.Setter));

        _applied[state] = resolved;
        CurrentState = state;
    }
}

/// <summary>Ordered visual-state groups attached to one template visual root.</summary>
public sealed class WclVisualStateGroupCollection
{
    private readonly List<WclVisualStateGroup> _groups = new();
    private readonly IReadOnlyList<WclVisualStateGroup> _readOnlyGroups;

    internal WclVisualStateGroupCollection() => _readOnlyGroups = _groups.AsReadOnly();
    public IReadOnlyList<WclVisualStateGroup> Groups => _readOnlyGroups;

    public void Add(WclVisualStateGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (_groups.Any(existing => string.Equals(existing.Name, group.Name, StringComparison.Ordinal)))
            throw new InvalidOperationException($"Visual state group '{group.Name}' is already present on this root.");
        _groups.Add(group);
    }
}

/// <summary>Attaches backend-neutral visual-state groups to a template root and performs manual state changes.</summary>
public static class WclVisualStateManager
{
    private static readonly ConditionalWeakTable<UIElement, WclVisualStateGroupCollection> GroupsByRoot = new();
    private static readonly ConditionalWeakTable<WclVisualStateSetter, SetterValueHolder> SetterValues = new();

    public static WclVisualStateGroupCollection GetVisualStateGroups(UIElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        return GroupsByRoot.GetValue(root, static _ => new WclVisualStateGroupCollection());
    }

    /// <summary>Creates a typed setter and stores its immutable value.</summary>
    public static WclVisualStateSetter Setter<TTarget, TValue>(
        string targetName, DependencyProperty<TValue> property, TValue value)
        where TTarget : UIElement
    {
        var setter = WclVisualStateSetter.Create<TTarget, TValue>(targetName, property, value);
        SetterValues.Add(setter, new SetterValueHolder(value!));
        return setter;
    }

    internal static object GetSetterValue(WclVisualStateSetter setter) => SetterValues.GetValue(
        setter, static _ => throw new InvalidOperationException("Setter value was not registered.")).Value;

    internal static UIElement? FindNamedElement(UIElement root, string name)
    {
        if (root is FrameworkElement element && string.Equals(element.Name, name, StringComparison.Ordinal))
            return root;
        foreach (var child in root.VisualChildren)
        {
            var found = FindNamedElement(child, name);
            if (found is not null) return found;
        }
        return null;
    }

    public static bool GoToState(WclControl control, string stateName)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateName);
        if (control.PresentedContent is not { } root ||
            !GroupsByRoot.TryGetValue(root, out var collection))
            return false;

        foreach (var group in collection.Groups)
        {
            var state = group.States.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, stateName, StringComparison.Ordinal));
            if (state is null) continue;
            group.SetCurrentState(state, control);
            return true;
        }
        return false;
    }

    private sealed record SetterValueHolder(object Value);
}
