using System.Runtime.CompilerServices;

namespace Wcl.Runtime;

/// <summary>A named visual state. Setter application is introduced by a later runtime milestone.</summary>
public sealed class WclVisualState
{
    public WclVisualState(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    /// <summary>The state name passed to <see cref="WclVisualStateManager.GoToState"/>.</summary>
    public string Name { get; }
}

/// <summary>A mutually-exclusive collection of visual states with one optional current state.</summary>
public sealed class WclVisualStateGroup
{
    private readonly List<WclVisualState> _states = new();
    private readonly IReadOnlyList<WclVisualState> _readOnlyStates;

    public WclVisualStateGroup(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        _readOnlyStates = _states.AsReadOnly();
    }

    /// <summary>Metadata name of this group; GoToState accepts state names, not group names.</summary>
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

    internal void SetCurrentState(WclVisualState state)
    {
        if (!_states.Contains(state))
            throw new InvalidOperationException("The state does not belong to this group.");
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

/// <summary>
/// Attaches backend-neutral visual-state groups to a template root and performs manual state changes.
/// State setters, transitions, and automatic triggers are intentionally separate milestones.
/// </summary>
public static class WclVisualStateManager
{
    private static readonly ConditionalWeakTable<UIElement, WclVisualStateGroupCollection> GroupsByRoot = new();

    /// <summary>Gets the mutable group collection owned by the supplied visual root.</summary>
    public static WclVisualStateGroupCollection GetVisualStateGroups(UIElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        return GroupsByRoot.GetValue(root, static _ => new WclVisualStateGroupCollection());
    }

    /// <summary>
    /// Activates the first matching state in the control's current template. Returns false without
    /// mutation when the template or state is absent. This operation never rebuilds the template.
    /// </summary>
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
            if (state is null)
                continue;

            group.SetCurrentState(state);
            return true;
        }

        return false;
    }
}
