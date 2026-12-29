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
    private readonly Action<object?> _validateValue;
    private readonly Action<UIElement, object, object?> _apply;
    private readonly Action<UIElement, object> _clear;

    private WclVisualStateSetter(
        string targetName,
        Type targetType,
        object? value,
        Action<object?> validateValue,
        Action<UIElement, object, object?> apply,
        Action<UIElement, object> clear)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetName);
        TargetName = targetName;
        _targetType = targetType;
        Value = value;
        _validateValue = validateValue;
        _apply = apply;
        _clear = clear;
    }

    public string TargetName { get; }
    internal object? Value { get; }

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

        void ValidateValue(object? boxedValue)
        {
            if (boxedValue is null)
            {
                if (typeof(TValue).IsValueType && Nullable.GetUnderlyingType(typeof(TValue)) is null)
                    throw new ArgumentException($"Null is not valid for dependency property '{property.Name}'.");
            }
            else if (boxedValue is not TValue)
            {
                throw new ArgumentException($"Setter value for '{property.Name}' has an invalid type.");
            }

            var typedValue = (TValue)boxedValue!;
            if (property.Metadata.ValidateValue is not null && !property.Metadata.ValidateValue(typedValue))
                throw new ArgumentException($"Value is invalid for dependency property '{property.Name}'.");
        }

        ValidateValue(value);
        return new WclVisualStateSetter(
            targetName,
            typeof(TTarget),
            value,
            ValidateValue,
            (element, source, boxedValue) =>
            {
                var target = (TTarget)element;
                target.SetValueFromVisualState(property, source, (TValue)boxedValue!);
            },
            (element, source) =>
            {
                if (element is TTarget target)
                    target.ClearValueFromVisualState(property, source);
            });
    }

    internal void Validate(UIElement target)
    {
        if (!_targetType.IsInstanceOfType(target))
            throw new InvalidOperationException(
                $"Visual-state target '{TargetName}' must be a '{_targetType.Name}', not '{target.GetType().Name}'.");
        _validateValue(Value);
    }

    internal void Apply(UIElement target, object source) => _apply(target, source, Value);

    internal void Clear(UIElement target, object source) => _clear(target, source);
}

/// <summary>Reports the previous and requested state for a group transition.</summary>
public sealed class WclVisualStateChangedEventArgs(
    WclVisualState? oldState,
    WclVisualState newState) : EventArgs
{
    public WclVisualState? OldState { get; } = oldState;
    public WclVisualState NewState { get; } = newState;
}

/// <summary>A mutually-exclusive collection of visual states with one optional current state.</summary>
public sealed class WclVisualStateGroup
{
    private readonly List<WclVisualState> _states = new();
    private readonly IReadOnlyList<WclVisualState> _readOnlyStates;
    private readonly Dictionary<WclVisualState, List<(UIElement Target, WclVisualStateSetter Setter)>> _applied = new();
    private WclVisualStateGroupCollection? _owner;

    public WclVisualStateGroup(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        _readOnlyStates = _states.AsReadOnly();
    }

    public string Name { get; }
    public IReadOnlyList<WclVisualState> States => _readOnlyStates;
    public WclVisualState? CurrentState { get; private set; }
    public event EventHandler<WclVisualStateChangedEventArgs>? CurrentStateChanging;
    public event EventHandler<WclVisualStateChangedEventArgs>? CurrentStateChanged;

    public void AddState(WclVisualState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (_states.Any(existing => string.Equals(existing.Name, state.Name, StringComparison.Ordinal)))
            throw new InvalidOperationException($"Visual state '{state.Name}' is already present in group '{Name}'.");
        _owner?.ValidateStateName(this, state.Name);
        _states.Add(state);
    }

    internal void AttachTo(WclVisualStateGroupCollection collection)
    {
        if (_owner is not null && !ReferenceEquals(_owner, collection))
            throw new InvalidOperationException($"Visual state group '{Name}' is already attached to another template root.");
        _owner = collection;
    }

    internal void SetCurrentState(WclVisualState state, WclControl control)
    {
        if (!_states.Contains(state))
            throw new InvalidOperationException("The state does not belong to this group.");
        if (ReferenceEquals(CurrentState, state))
            return;

        if (control.Template is null)
            throw new InvalidOperationException("Visual states can be changed only on a control with an active ControlTemplate.");
        var root = control.PresentedContent ??
            throw new InvalidOperationException("The control has no instantiated template root.");

        var transition = new WclVisualStateChangedEventArgs(CurrentState, state);
        var resolved = new List<(UIElement Target, WclVisualStateSetter Setter)>();
        foreach (var setter in state.Setters)
        {
            var target = WclVisualStateManager.FindNamedElement(root, setter.TargetName) ??
                throw new InvalidOperationException($"Visual-state target '{setter.TargetName}' was not found.");
            setter.Validate(target);
            resolved.Add((target, setter));
        }

        // Validate the entire target state before notifying listeners or mutating either value layer.
        CurrentStateChanging?.Invoke(this, transition);

        // All target names and target types are checked before the old state is removed.
        if (CurrentState is not null && _applied.TryGetValue(CurrentState, out var previous))
        {
            foreach (var item in previous)
                item.Setter.Clear(item.Target, this);
            _applied.Remove(CurrentState);
        }

        foreach (var item in resolved)
            item.Setter.Apply(item.Target, this);

        _applied[state] = resolved;
        CurrentState = state;
        CurrentStateChanged?.Invoke(this, transition);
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
        foreach (var state in group.States)
            ValidateStateName(group, state.Name);
        group.AttachTo(this);
        _groups.Add(group);
    }

    internal void ValidateStateName(WclVisualStateGroup owner, string stateName)
    {
        if (_groups.Any(group => !ReferenceEquals(group, owner) &&
            group.States.Any(state => string.Equals(state.Name, stateName, StringComparison.Ordinal))))
            throw new InvalidOperationException($"Visual state '{stateName}' is duplicated in this template.");
    }
}

/// <summary>Attaches backend-neutral visual-state groups to a template root and performs manual state changes.</summary>
public static class WclVisualStateManager
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UIElement, WclVisualStateGroupCollection> GroupsByRoot = new();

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
        return WclVisualStateSetter.Create<TTarget, TValue>(targetName, property, value);
    }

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

    /// <summary>Changes the first matching state name, preserving the original WCL convenience API.</summary>
    public static bool GoToState(WclControl control, string stateName)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateName);
        if (control.Template is null || control.PresentedContent is not { } root ||
            !GroupsByRoot.TryGetValue(root, out var collection))
            return false;

        foreach (var group in collection.Groups)
        {
            if (TryGoToState(control, group, stateName))
                return true;
        }
        return false;
    }

    /// <summary>Changes a state only within the named group, avoiding collisions between groups.</summary>
    public static bool GoToState(WclControl control, string groupName, string stateName)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentException.ThrowIfNullOrWhiteSpace(groupName);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateName);
        if (control.Template is null || control.PresentedContent is not { } root ||
            !GroupsByRoot.TryGetValue(root, out var collection))
            return false;

        var group = collection.Groups.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, groupName, StringComparison.Ordinal));
        return group is not null && TryGoToState(control, group, stateName);
    }

    private static bool TryGoToState(WclControl control, WclVisualStateGroup group, string stateName)
    {
        var state = group.States.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, stateName, StringComparison.Ordinal));
        if (state is null)
            return false;
        group.SetCurrentState(state, control);
        return true;
    }

}
