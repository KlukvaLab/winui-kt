namespace Wcl.Runtime;

/// <summary>Route direction used when a WCL routed event is raised.</summary>
public enum WclRoutingStrategy
{
    /// <summary>Invokes handlers only on the source element.</summary>
    Direct,
    /// <summary>Invokes handlers from the root of the visual route toward the source.</summary>
    Tunnel,
    /// <summary>Invokes handlers from the source toward the root of the visual route.</summary>
    Bubble
}

/// <summary>Base arguments shared by WCL routed events.</summary>
public class WclRoutedEventArgs : EventArgs
{
    /// <summary>Creates event arguments for the specified routed event.</summary>
    public WclRoutedEventArgs(WclRoutedEvent routedEvent)
    {
        RoutedEvent = routedEvent ?? throw new ArgumentNullException(nameof(routedEvent));
    }

    /// <summary>Gets the event descriptor for the current route.</summary>
    public WclRoutedEvent? RoutedEvent { get; internal set; }

    /// <summary>Gets the original element that raised the event.</summary>
    public UIElement? OriginalSource { get; internal set; }

    /// <summary>Gets the current event source.</summary>
    public UIElement? Source { get; internal set; }

    /// <summary>Gets or sets whether the event has been handled.</summary>
    public bool Handled { get; set; }
}

/// <summary>A registered routed event and its class-handler table.</summary>
public sealed class WclRoutedEvent
{
    private static readonly object RegistryGate = new();
    private static readonly Dictionary<(Type Owner, string Name), WclRoutedEvent> Registry = new();
    private readonly object _classHandlerGate = new();
    private readonly List<ClassHandlerRegistration> _classHandlers = new();

    private WclRoutedEvent(string name, Type ownerType, WclRoutingStrategy routingStrategy)
    {
        Name = name;
        OwnerType = ownerType;
        RoutingStrategy = routingStrategy;
    }

    /// <summary>Gets the registered event name.</summary>
    public string Name { get; }

    /// <summary>Gets the type that registered the event.</summary>
    public Type OwnerType { get; }

    /// <summary>Gets the route strategy.</summary>
    public WclRoutingStrategy RoutingStrategy { get; }

    /// <summary>Registers a routed event for a WCL UIElement owner type.</summary>
    public static WclRoutedEvent Register<TOwner>(string name, WclRoutingStrategy routingStrategy = WclRoutingStrategy.Bubble)
        where TOwner : UIElement
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(routingStrategy))
            throw new ArgumentOutOfRangeException(nameof(routingStrategy));

        lock (RegistryGate)
        {
            var key = (typeof(TOwner), name);
            if (Registry.ContainsKey(key))
                throw new InvalidOperationException($"Routed event '{typeof(TOwner).Name}.{name}' is already registered.");

            var routedEvent = new WclRoutedEvent(name, typeof(TOwner), routingStrategy);
            Registry.Add(key, routedEvent);
            return routedEvent;
        }
    }

    /// <summary>Registers a class handler for the specified UIElement-derived type.</summary>
    public void RegisterClassHandler<TTarget>(EventHandler<WclRoutedEventArgs> handler, bool handledEventsToo = false)
        where TTarget : UIElement
    {
        ArgumentNullException.ThrowIfNull(handler);
        var targetType = typeof(TTarget);
        if (!OwnerType.IsAssignableFrom(targetType))
            throw new ArgumentException(
                $"Class handler type '{targetType.Name}' must derive from event owner '{OwnerType.Name}'.",
                nameof(TTarget));

        lock (_classHandlerGate)
            _classHandlers.Add(new ClassHandlerRegistration(targetType, handler, handledEventsToo, _classHandlers.Count));
    }

    internal void InvokeClassHandlers(UIElement target, WclRoutedEventArgs args)
    {
        ClassHandlerRegistration[] handlers;
        lock (_classHandlerGate)
        {
            handlers = _classHandlers
                .Where(registration => registration.TargetType.IsInstanceOfType(target))
                .OrderBy(registration => GetInheritanceDistance(target.GetType(), registration.TargetType))
                .ThenBy(registration => registration.Order)
                .ToArray();
        }

        foreach (var registration in handlers)
        {
            if (!args.Handled || registration.HandledEventsToo)
                registration.Handler(target, args);
        }
    }

    private static int GetInheritanceDistance(Type actualType, Type targetType)
    {
        var distance = 0;
        for (var current = actualType; current is not null; current = current.BaseType, distance++)
        {
            if (current == targetType)
                return distance;
        }
        return int.MaxValue;
    }

    private sealed record ClassHandlerRegistration(
        Type TargetType,
        EventHandler<WclRoutedEventArgs> Handler,
        bool HandledEventsToo,
        int Order);
}
