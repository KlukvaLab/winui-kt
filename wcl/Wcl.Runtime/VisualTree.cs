using System.Collections.ObjectModel;

namespace Wcl.Runtime;

/// <summary>Describes a change to an element's effective data context.</summary>
public sealed class WclDataContextChangedEventArgs(object? oldValue, object? newValue) : EventArgs
{
    public object? OldValue { get; } = oldValue;
    public object? NewValue { get; } = newValue;
}

/// <summary>
/// Base object for elements that participate in the WCL visual tree. Visual-tree mutation,
/// routed-event registration, and event delivery are thread-affine and must occur on the
/// owning UI thread; this runtime type does not provide cross-thread synchronization.
/// </summary>
public class UIElement : DependencyObject
{
    private readonly List<UIElement> _visualChildren = new();
    private readonly ReadOnlyCollection<UIElement> _readOnlyVisualChildren;
    private readonly Dictionary<WclRoutedEvent, List<InstanceHandlerRegistration>> _eventHandlers = new();

    /// <summary>Initializes an element with an empty visual-child collection.</summary>
    public UIElement()
    {
        _readOnlyVisualChildren = _visualChildren.AsReadOnly();
    }

    /// <summary>Gets the visual parent, or null when this element is detached.</summary>
    public UIElement? Parent { get; private set; }

    /// <summary>Raised when this element or one of its descendants invalidates layout.</summary>
    public event EventHandler<WclLayoutInvalidatedEventArgs>? LayoutInvalidated;

    /// <summary>Raised on an element and its descendants when an ancestor relationship changes.</summary>
    public event EventHandler? VisualTreeChanged;

    /// <summary>Marks this element's measure and arrange results as stale.</summary>
    public void InvalidateMeasure()
    {
        if (this is FrameworkElement element)
            element.MarkMeasureInvalid();
        LayoutInvalidated?.Invoke(this, new WclLayoutInvalidatedEventArgs(WclLayoutInvalidationKind.Measure));
        if (Parent is FrameworkElement parent)
            parent.InvalidateMeasure();
    }

    /// <summary>Marks this element's arrange result as stale.</summary>
    public void InvalidateArrange()
    {
        if (this is FrameworkElement element)
            element.MarkArrangeInvalid();
        LayoutInvalidated?.Invoke(this, new WclLayoutInvalidatedEventArgs(WclLayoutInvalidationKind.Arrange));
        if (Parent is FrameworkElement parent)
            parent.InvalidateArrange();
    }

    /// <summary>Gets the read-only list of visual children owned by this element.</summary>
    public IReadOnlyList<UIElement> VisualChildren => _readOnlyVisualChildren;

    /// <summary>Adds a visual child, enforcing single-parent ownership and acyclic trees.</summary>
    protected void AddVisualChild(UIElement child)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (ReferenceEquals(child, this))
            throw new InvalidOperationException("An element cannot be its own visual child.");
        if (child.Parent is not null)
            throw new InvalidOperationException("The visual child already has a parent.");

        for (UIElement? ancestor = this; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (ReferenceEquals(ancestor, child))
                throw new InvalidOperationException("Adding this child would create a visual-tree cycle.");
        }

        child.Parent = this;
        _visualChildren.Add(child);
        child.OnVisualParentChanged();
        child.NotifyVisualTreeChangedRecursively();
        OnVisualChildrenChanged();
    }

    /// <summary>Removes a visual child and clears its parent link.</summary>
    protected bool RemoveVisualChild(UIElement child)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (!_visualChildren.Remove(child))
            return false;

        child.Parent = null;
        child.OnVisualParentChanged();
        child.NotifyVisualTreeChangedRecursively();
        OnVisualChildrenChanged();
        return true;
    }

    /// <summary>Atomically replaces a visual child while maintaining parent links.</summary>
    protected void ReplaceVisualChild(UIElement? oldChild, UIElement? newChild)
    {
        if (ReferenceEquals(oldChild, newChild))
            return;

        if (newChild is not null)
        {
            if (ReferenceEquals(newChild, this))
                throw new InvalidOperationException("An element cannot be its own visual child.");
            if (newChild.Parent is not null)
                throw new InvalidOperationException("The visual child already has a parent.");
            for (UIElement? ancestor = this; ancestor is not null; ancestor = ancestor.Parent)
            {
                if (ReferenceEquals(ancestor, newChild))
                    throw new InvalidOperationException("Adding this child would create a visual-tree cycle.");
            }
        }

        if (oldChild is not null)
        {
            _visualChildren.Remove(oldChild);
            oldChild.Parent = null;
        }

        if (newChild is not null)
        {
            _visualChildren.Add(newChild);
            newChild.Parent = this;
        }
        oldChild?.OnVisualParentChanged();
        oldChild?.NotifyVisualTreeChangedRecursively();
        newChild?.OnVisualParentChanged();
        newChild?.NotifyVisualTreeChangedRecursively();
        OnVisualChildrenChanged();
    }

    /// <summary>Adds an instance handler for a routed event.</summary>
    public void AddHandler(WclRoutedEvent routedEvent, EventHandler<WclRoutedEventArgs> handler, bool handledEventsToo = false)
    {
        ArgumentNullException.ThrowIfNull(routedEvent);
        ArgumentNullException.ThrowIfNull(handler);
        if (!_eventHandlers.TryGetValue(routedEvent, out var handlers))
            _eventHandlers.Add(routedEvent, handlers = new List<InstanceHandlerRegistration>());
        handlers.Add(new InstanceHandlerRegistration(handler, handledEventsToo));
    }

    /// <summary>Removes the first matching instance handler for a routed event.</summary>
    public bool RemoveHandler(WclRoutedEvent routedEvent, EventHandler<WclRoutedEventArgs> handler)
    {
        ArgumentNullException.ThrowIfNull(routedEvent);
        ArgumentNullException.ThrowIfNull(handler);
        if (!_eventHandlers.TryGetValue(routedEvent, out var handlers))
            return false;

        var index = handlers.FindIndex(registration => registration.Handler == handler);
        if (index < 0)
            return false;
        handlers.RemoveAt(index);
        if (handlers.Count == 0)
            _eventHandlers.Remove(routedEvent);
        return true;
    }

    /// <summary>Raises a routed event and invokes class and instance handlers along the visual route.</summary>
    public void RaiseEvent(WclRoutedEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var routedEvent = args.RoutedEvent ?? throw new ArgumentException("RoutedEvent must be set before raising.", nameof(args));
        if (!routedEvent.OwnerType.IsInstanceOfType(this))
            throw new InvalidOperationException($"Event '{routedEvent.Name}' cannot be raised by '{GetType().Name}'.");

        args.OriginalSource ??= this;
        args.Source ??= this;
        var route = new List<UIElement>();
        for (UIElement? current = this; current is not null; current = current.Parent)
            route.Add(current);

        switch (routedEvent.RoutingStrategy)
        {
            case WclRoutingStrategy.Direct:
                InvokeHandlers(this, routedEvent, args);
                break;
            case WclRoutingStrategy.Bubble:
                foreach (var target in route)
                    InvokeHandlers(target, routedEvent, args);
                break;
            case WclRoutingStrategy.Tunnel:
                for (var index = route.Count - 1; index >= 0; index--)
                    InvokeHandlers(route[index], routedEvent, args);
                break;
            default:
                throw new InvalidOperationException($"Unknown routing strategy '{routedEvent.RoutingStrategy}'.");
        }
    }

    private static void InvokeHandlers(UIElement target, WclRoutedEvent routedEvent, WclRoutedEventArgs args)
    {
        args.Source = target;
        routedEvent.InvokeClassHandlers(target, args);
        if (!target._eventHandlers.TryGetValue(routedEvent, out var handlers))
            return;

        foreach (var registration in handlers.ToArray())
        {
            if (!args.Handled || registration.HandledEventsToo)
                registration.Handler(target, args);
        }
    }

    protected virtual void OnVisualParentChanged() { }

    private void NotifyVisualTreeChangedRecursively()
    {
        VisualTreeChanged?.Invoke(this, EventArgs.Empty);
        foreach (var child in _visualChildren.ToArray())
            child.NotifyVisualTreeChangedRecursively();
    }

    /// <summary>Called after this element's visual-child collection changes.</summary>
    protected virtual void OnVisualChildrenChanged()
    {
        InvalidateMeasure();
    }

    private sealed record InstanceHandlerRegistration(
        EventHandler<WclRoutedEventArgs> Handler,
        bool HandledEventsToo);
}

/// <summary>Describes a value changed by native platform/user interaction.</summary>
public sealed class WclBindingTargetValueChangedEventArgs(string propertyName, object? value) : EventArgs
{
    public string PropertyName { get; } = propertyName;
    public object? Value { get; } = value;
}

/// <summary>Base for WCL elements with shared layout and presentation properties.</summary>
public partial class FrameworkElement : UIElement
{
    /// <summary>Raised when a framework property changes and a backend should refresh its native element.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Raised only for values changed by user/platform interaction, not by binding application.</summary>
    public event EventHandler<WclBindingTargetValueChangedEventArgs>? BindingTargetValueChanged;

    private FrameworkElement? _dataContextParent;
    private object? _localDataContext;
    private object? _lastEffectiveDataContext;
    private bool _hasLocalDataContext;
    private readonly List<IDisposable> _bindings = new();
    public event EventHandler<WclDataContextChangedEventArgs>? DataContextChanged;
    /// <summary>Gets or sets the local data context, or the value inherited from the visual parent.</summary>
    public object? DataContext
    {
        get => _hasLocalDataContext ? _localDataContext : _dataContextParent?.DataContext;
        set { _localDataContext = value; _hasLocalDataContext = true; RaiseDataContextChanged(DataContext); }
    }
    /// <summary>Clears the local value and resumes inheritance from the visual parent.</summary>
    public void ClearDataContext()
    {
        if (!_hasLocalDataContext) return;
        _localDataContext = null;
        _hasLocalDataContext = false;
        RaiseDataContextChanged(DataContext);
    }
    /// <summary>Gets or sets the XAML name of this element within its owning namescope.</summary>
    public string? Name { get; set; }

    /// <summary>Gets the resources declared directly on this element.</summary>
    public WclResourceDictionary Resources { get; } = new();

    /// <summary>Searches this element's resources and then each visual ancestor's resources.</summary>
    public bool TryFindResource(string key, out object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        for (UIElement? current = this; current is not null; current = current.Parent)
        {
            if (current is FrameworkElement frameworkElement &&
                frameworkElement.Resources.TryGetValue(key, ActualTheme, out value))
                return true;
        }

        value = null;
        return false;
    }

    /// <summary>Finds a resource in this element or its ancestors, or throws when it is missing.</summary>
    public object FindResource(string key) =>
        TryFindResource(key, out var value)
            ? value!
            : throw new KeyNotFoundException($"Resource '{key}' was not found in the element resource scope.");

    /// <summary>Notifies backend adapters that framework state changed.</summary>
    protected void NotifyStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>Reports a value changed by platform/user interaction to active TwoWay bindings.</summary>
    protected internal void NotifyBindingTargetValueChanged(string propertyName, object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        BindingTargetValueChanged?.Invoke(this, new WclBindingTargetValueChangedEventArgs(propertyName, value));
    }
    protected override void OnVisualParentChanged()
    {
        if (_dataContextParent is not null) _dataContextParent.DataContextChanged -= OnDataContextParentChanged;
        _dataContextParent = Parent as FrameworkElement;
        if (_dataContextParent is not null) _dataContextParent.DataContextChanged += OnDataContextParentChanged;
        RaiseDataContextChanged(DataContext);
        OnThemeVisualParentChanged();
        OnWclResourceParentChanged();
    }
    private void OnDataContextParentChanged(object? sender, WclDataContextChangedEventArgs args) => RaiseDataContextChanged(DataContext);
    private void RaiseDataContextChanged(object? value)
    {
        var old = _lastEffectiveDataContext;
        _lastEffectiveDataContext = value;
        if (!ReferenceEquals(old, value)) DataContextChanged?.Invoke(this, new WclDataContextChangedEventArgs(old, value));
    }

    internal void RegisterBinding(IDisposable binding) => _bindings.Add(binding);
    internal void UnregisterBinding(IDisposable binding) => _bindings.Remove(binding);

    /// <summary>Disposes bindings on this element and all descendants, detaching external subscriptions.</summary>
    public void DisposeBindings() => DisposeBindingsRecursively();

    internal void DisposeBindingsRecursively()
    {
        foreach (var child in VisualChildren.OfType<FrameworkElement>().ToArray()) child.DisposeBindingsRecursively();
        foreach (var binding in _bindings.ToArray()) binding.Dispose();
    }

    /// <summary>Identifies the Width dependency property.</summary>
    public static readonly DependencyProperty<double> WidthProperty =
        DependencyProperty<double>.Register<FrameworkElement>(
            "Width", new PropertyMetadata<double>(double.NaN, IsValidDimension, OnMeasurePropertyChanged));

    /// <summary>Identifies the Height dependency property.</summary>
    public static readonly DependencyProperty<double> HeightProperty =
        DependencyProperty<double>.Register<FrameworkElement>(
            "Height", new PropertyMetadata<double>(double.NaN, IsValidDimension, OnMeasurePropertyChanged));

    /// <summary>Identifies the Margin dependency property.</summary>
    public static readonly DependencyProperty<WclThickness> MarginProperty =
        DependencyProperty<WclThickness>.Register<FrameworkElement>(
            "Margin", new PropertyMetadata<WclThickness>(default, IsValidThickness, OnMeasurePropertyChanged));

    /// <summary>Identifies the horizontal alignment dependency property.</summary>
    public static readonly DependencyProperty<WclHorizontalAlignment> HorizontalAlignmentProperty =
        DependencyProperty<WclHorizontalAlignment>.Register<FrameworkElement>(
            "HorizontalAlignment", new PropertyMetadata<WclHorizontalAlignment>(WclHorizontalAlignment.Stretch, Enum.IsDefined, OnArrangePropertyChanged));

    /// <summary>Identifies the vertical alignment dependency property.</summary>
    public static readonly DependencyProperty<WclVerticalAlignment> VerticalAlignmentProperty =
        DependencyProperty<WclVerticalAlignment>.Register<FrameworkElement>(
            "VerticalAlignment", new PropertyMetadata<WclVerticalAlignment>(WclVerticalAlignment.Stretch, Enum.IsDefined, OnArrangePropertyChanged));

    /// <summary>Identifies the visibility dependency property.</summary>
    public static readonly DependencyProperty<WclVisibility> VisibilityProperty =
        DependencyProperty<WclVisibility>.Register<FrameworkElement>(
            "Visibility", new PropertyMetadata<WclVisibility>(WclVisibility.Visible, Enum.IsDefined, OnMeasurePropertyChanged));

    /// <summary>Identifies the enabled-state dependency property.</summary>
    public static readonly DependencyProperty<bool> IsEnabledProperty =
        DependencyProperty<bool>.Register<FrameworkElement>(
            "IsEnabled", new PropertyMetadata<bool>(true, propertyChanged: OnPresentationPropertyChanged));

    /// <summary>Identifies the opacity dependency property.</summary>
    public static readonly DependencyProperty<double> OpacityProperty =
        DependencyProperty<double>.Register<FrameworkElement>(
            "Opacity", new PropertyMetadata<double>(1d, value => double.IsFinite(value) && value is >= 0 and <= 1, OnPresentationPropertyChanged));

    /// <summary>Identifies the optional focusability override.</summary>
    public static readonly DependencyProperty<bool?> FocusableProperty =
        DependencyProperty<bool?>.Register<FrameworkElement>(nameof(Focusable), new PropertyMetadata<bool?>(null, propertyChanged: OnPresentationPropertyChanged));

    /// <summary>Identifies the optional tab-order override.</summary>
    public static readonly DependencyProperty<int?> TabIndexProperty =
        DependencyProperty<int?>.Register<FrameworkElement>(nameof(TabIndex), new PropertyMetadata<int?>(null, propertyChanged: OnPresentationPropertyChanged));

    /// <summary>Identifies the UI Automation name.</summary>
    public static readonly DependencyProperty<string?> AutomationNameProperty =
        DependencyProperty<string?>.Register<FrameworkElement>(nameof(AutomationName), new PropertyMetadata<string?>(null, propertyChanged: OnPresentationPropertyChanged));

    /// <summary>Identifies the UI Automation help text.</summary>
    public static readonly DependencyProperty<string?> AutomationHelpTextProperty =
        DependencyProperty<string?>.Register<FrameworkElement>(nameof(AutomationHelpText), new PropertyMetadata<string?>(null, propertyChanged: OnPresentationPropertyChanged));

    /// <summary>Identifies the UI Automation identifier.</summary>
    public static readonly DependencyProperty<string?> AutomationIdProperty =
        DependencyProperty<string?>.Register<FrameworkElement>(nameof(AutomationId), new PropertyMetadata<string?>(null, propertyChanged: OnPresentationPropertyChanged));

    /// <summary>Gets or sets the requested width; NaN means automatic sizing.</summary>
    public double Width { get => GetValue(WidthProperty); set => SetValue(WidthProperty, value); }
    /// <summary>Gets or sets the requested height; NaN means automatic sizing.</summary>
    public double Height { get => GetValue(HeightProperty); set => SetValue(HeightProperty, value); }
    /// <summary>Gets or sets the outer margin.</summary>
    public WclThickness Margin { get => GetValue(MarginProperty); set => SetValue(MarginProperty, value); }
    /// <summary>Gets or sets horizontal alignment.</summary>
    public WclHorizontalAlignment HorizontalAlignment { get => GetValue(HorizontalAlignmentProperty); set => SetValue(HorizontalAlignmentProperty, value); }
    /// <summary>Gets or sets vertical alignment.</summary>
    public WclVerticalAlignment VerticalAlignment { get => GetValue(VerticalAlignmentProperty); set => SetValue(VerticalAlignmentProperty, value); }
    /// <summary>Gets or sets visibility.</summary>
    public WclVisibility Visibility { get => GetValue(VisibilityProperty); set => SetValue(VisibilityProperty, value); }
    /// <summary>Gets or sets whether the element is enabled.</summary>
    public bool IsEnabled { get => GetValue(IsEnabledProperty); set => SetValue(IsEnabledProperty, value); }
    /// <summary>Gets or sets opacity in the inclusive range from zero to one.</summary>
    public double Opacity { get => GetValue(OpacityProperty); set => SetValue(OpacityProperty, value); }

    /// <summary>Gets or sets an optional native focusability override.</summary>
    public bool? Focusable { get => GetValue(FocusableProperty); set => SetValue(FocusableProperty, value); }
    /// <summary>Gets or sets an optional native tab-order override.</summary>
    public int? TabIndex { get => GetValue(TabIndexProperty); set => SetValue(TabIndexProperty, value); }
    /// <summary>Gets or sets the UI Automation name.</summary>
    public string? AutomationName { get => GetValue(AutomationNameProperty); set => SetValue(AutomationNameProperty, value); }
    /// <summary>Gets or sets the UI Automation help text.</summary>
    public string? AutomationHelpText { get => GetValue(AutomationHelpTextProperty); set => SetValue(AutomationHelpTextProperty, value); }
    /// <summary>Gets or sets the UI Automation identifier.</summary>
    public string? AutomationId { get => GetValue(AutomationIdProperty); set => SetValue(AutomationIdProperty, value); }

    private static void OnMeasurePropertyChanged<T>(DependencyObject target, T oldValue, T newValue)
    {
        var element = (FrameworkElement)target;
        element.InvalidateMeasure();
        element.NotifyStateChanged();
    }

    private static void OnArrangePropertyChanged<T>(DependencyObject target, T oldValue, T newValue)
    {
        var element = (FrameworkElement)target;
        element.InvalidateArrange();
        element.NotifyStateChanged();
    }

    private static void OnPresentationPropertyChanged<T>(DependencyObject target, T oldValue, T newValue) =>
        ((FrameworkElement)target).NotifyStateChanged();

    private static bool IsValidDimension(double value) =>
        double.IsNaN(value) || (double.IsFinite(value) && value >= 0);

    private static bool IsValidThickness(WclThickness value) => value.IsValid;
}

/// <summary>Base for elements that own an ordered collection of visual children.</summary>
public abstract class WclPanel : FrameworkElement
{
    /// <summary>Gets the panel's ordered visual children.</summary>
    public IReadOnlyList<UIElement> Children => VisualChildren;

    /// <summary>Adds a child and establishes its single visual parent.</summary>
    public void AddChild(UIElement child) => AddVisualChild(child);

    /// <summary>Removes a child and clears its visual parent.</summary>
    public bool RemoveChild(UIElement child) => RemoveVisualChild(child);
}

/// <summary>Base for elements that own at most one visual content element.</summary>
public class WclContentControl : WclContentPresenter
{
    /// <summary>Identifies the inner padding dependency property.</summary>
    public static readonly DependencyProperty<WclThickness> PaddingProperty =
        DependencyProperty<WclThickness>.Register<WclContentControl>(
            nameof(Padding), new PropertyMetadata<WclThickness>(default, value => value.IsValid, OnPaddingChanged));

    /// <summary>Gets or sets the space between the control boundary and its content.</summary>
    public WclThickness Padding { get => GetValue(PaddingProperty); set => SetValue(PaddingProperty, value); }

    /// <inheritdoc />
    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        if (PresentedContent is not FrameworkElement child || child.Visibility == WclVisibility.Collapsed)
            return new WclSize(Padding.Left + Padding.Right, Padding.Top + Padding.Bottom);

        var childWidth = Subtract(availableSize.Width, Padding.Left + Padding.Right);
        var childHeight = Subtract(availableSize.Height, Padding.Top + Padding.Bottom);
        child.Measure(new WclSize(childWidth, childHeight));
        return new WclSize(
            child.DesiredSize.Width + Padding.Left + Padding.Right,
            child.DesiredSize.Height + Padding.Top + Padding.Bottom);
    }

    /// <inheritdoc />
    protected override void ArrangeOverride(WclSize finalSize)
    {
        if (PresentedContent is not FrameworkElement child)
            return;

        var width = Math.Max(0, finalSize.Width - Padding.Left - Padding.Right);
        var height = Math.Max(0, finalSize.Height - Padding.Top - Padding.Bottom);
        child.Arrange(new WclRect(
            ArrangedRect.X + Padding.Left,
            ArrangedRect.Y + Padding.Top,
            width,
            height));
    }

    private static double Subtract(double value, double amount) =>
        double.IsPositiveInfinity(value) ? value : Math.Max(0, value - amount);

    private static void OnPaddingChanged(DependencyObject target, WclThickness oldValue, WclThickness newValue)
    {
        var control = (WclContentControl)target;
        control.InvalidateMeasure();
        control.NotifyContentStateChanged();
    }

    private void NotifyContentStateChanged() => NotifyStateChanged();
}

/// <summary>A single-child container with backend-neutral content ownership and layout.</summary>
public class WclBorder : WclContentControl
{
}

/// <summary>A scoped name registry for resolving named elements.</summary>
public sealed class WclNameScope
{
    private readonly Dictionary<string, UIElement> _elements = new(StringComparer.Ordinal);

    /// <summary>Raised whenever a name becomes available or is removed.</summary>
    public event EventHandler? Changed;

    /// <summary>Registers a name. Duplicate names are rejected.</summary>
    public void Register(string name, UIElement element)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(element);
        if (!_elements.TryAdd(name, element))
            throw new WclTemplateValidationException(new WclRuntimeDiagnostic(
                WclRuntimeDiagnosticCodes.DuplicateTemplateName,
                WclDiagnosticSeverity.Error,
                $"An element named '{name}' is already registered in this namescope.",
                name));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Creates a namescope containing every named FrameworkElement in a visual subtree.</summary>
    public static WclNameScope CreateFromVisualTree(UIElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var scope = new WclNameScope();
        var pending = new Stack<UIElement>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is FrameworkElement { Name: { Length: > 0 } name } frameworkElement)
                scope.Register(name, frameworkElement);

            for (var index = current.VisualChildren.Count - 1; index >= 0; index--)
                pending.Push(current.VisualChildren[index]);
        }

        return scope;
    }

    /// <summary>Finds a previously registered element, or null if the name is unknown.</summary>
    public UIElement? FindName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return _elements.GetValueOrDefault(name);
    }

    /// <summary>Unregisters a name only when it currently refers to the supplied element.</summary>
    public bool Unregister(string name, UIElement element)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(element);
        return _elements.TryGetValue(name, out var current) &&
               ReferenceEquals(current, element) && RemoveRegisteredName(name);
    }

    private bool RemoveRegisteredName(string name)
    {
        var removed = _elements.Remove(name);
        if (removed) Changed?.Invoke(this, EventArgs.Empty);
        return removed;
    }
}

/// <summary>Four-sided thickness independent of any rendering framework.</summary>
public readonly record struct WclThickness(double Left, double Top, double Right, double Bottom)
{
    /// <summary>Creates a thickness with the same value on all four sides.</summary>
    public WclThickness(double uniform) : this(uniform, uniform, uniform, uniform) { }
    /// <summary>Creates a thickness with horizontal and vertical values shared by opposite sides.</summary>
    public WclThickness(double horizontal, double vertical) : this(horizontal, vertical, horizontal, vertical) { }

    /// <summary>Returns true when every side is finite and non-negative.</summary>
    public bool IsValid => double.IsFinite(Left) && double.IsFinite(Top) &&
        double.IsFinite(Right) && double.IsFinite(Bottom) &&
        Left >= 0 && Top >= 0 && Right >= 0 && Bottom >= 0;
}

/// <summary>Horizontal alignment values used by the WCL framework model.</summary>
public enum WclHorizontalAlignment
{
    /// <summary>Aligns to the left edge.</summary>
    Left,
    /// <summary>Centers horizontally.</summary>
    Center,
    /// <summary>Aligns to the right edge.</summary>
    Right,
    /// <summary>Fills the available horizontal space.</summary>
    Stretch
}

/// <summary>Vertical alignment values used by the WCL framework model.</summary>
public enum WclVerticalAlignment
{
    /// <summary>Aligns to the top edge.</summary>
    Top,
    /// <summary>Centers vertically.</summary>
    Center,
    /// <summary>Aligns to the bottom edge.</summary>
    Bottom,
    /// <summary>Fills the available vertical space.</summary>
    Stretch
}

/// <summary>Visibility values used by the WCL framework model.</summary>
public enum WclVisibility
{
    /// <summary>Participates in layout and is rendered.</summary>
    Visible,
    /// <summary>Participates in layout but is not rendered.</summary>
    Hidden,
    /// <summary>Does not participate in layout or rendering.</summary>
    Collapsed
}
