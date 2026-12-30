namespace Wcl.Runtime;

/// <summary>A backend-neutral factory for a templated control's visual tree.</summary>
public sealed class WclControlTemplate
{
    private readonly Func<WclControl, UIElement> _factory;

    public WclControlTemplate(Func<WclControl, UIElement> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    public UIElement Build(WclControl templatedParent)
    {
        ArgumentNullException.ThrowIfNull(templatedParent);
        using var guard = WclTemplateBuildGuard.Enter(this);
        var root = _factory(templatedParent);
        return root ?? throw new WclTemplateValidationException(new WclRuntimeDiagnostic(
            WclRuntimeDiagnosticCodes.MissingTemplateRoot,
            WclDiagnosticSeverity.Error,
            "A WCL control template must return a visual element."));
    }
}

/// <summary>A reusable backend-neutral factory for turning a data item into a visual element.</summary>
public sealed class WclDataTemplate
{
    private readonly Func<object?, UIElement> _factory;

    /// <summary>Creates a template from a factory that receives the content item.</summary>
    public WclDataTemplate(Func<object?, UIElement> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    /// <summary>Creates one visual instance for the supplied content item.</summary>
    public UIElement Build(object? content)
    {
        using var guard = WclTemplateBuildGuard.Enter(this);
        return _factory(content) ?? throw new InvalidOperationException("A WCL data template must return a visual element.");
    }
}

/// <summary>Presents arbitrary data or a visual element through an optional data template.</summary>
public class WclContentPresenter : FrameworkElement
{
    /// <summary>Identifies the data or visual content value.</summary>
    public static readonly DependencyProperty<object?> ContentProperty =
        DependencyProperty<object?>.Register<WclContentPresenter>(
            nameof(Content), new PropertyMetadata<object?>(null, propertyChanged: OnContentChanged));

    /// <summary>Identifies the optional data template used to create the presented visual.</summary>
    public static readonly DependencyProperty<WclDataTemplate?> ContentTemplateProperty =
        DependencyProperty<WclDataTemplate?>.Register<WclContentPresenter>(
            nameof(ContentTemplate), new PropertyMetadata<WclDataTemplate?>(null, propertyChanged: OnContentTemplateChanged));

    private UIElement? _presentedContent;

    /// <summary>Gets or sets the arbitrary data item or direct visual content.</summary>
    public object? Content { get => GetValue(ContentProperty); set => SetValue(ContentProperty, value); }

    /// <summary>Gets or sets the optional template used to create the visual content.</summary>
    public WclDataTemplate? ContentTemplate
    {
        get => GetValue(ContentTemplateProperty);
        set => SetValue(ContentTemplateProperty, value);
    }

    /// <summary>Gets the visual element currently generated from Content and ContentTemplate.</summary>
    public UIElement? PresentedContent => _presentedContent;

    /// <inheritdoc />
    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        if (PresentedContent is not FrameworkElement child || child.Visibility == WclVisibility.Collapsed)
            return WclSize.Zero;

        child.Measure(availableSize);
        return child.DesiredSize;
    }

    /// <inheritdoc />
    protected override void ArrangeOverride(WclSize finalSize)
    {
        if (PresentedContent is not FrameworkElement child)
            return;

        child.Arrange(new WclRect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));
    }

    private static void OnContentChanged(DependencyObject target, object? oldValue, object? newValue) =>
        ((WclContentPresenter)target).OnContentChanged();

    protected virtual void OnContentChanged() => UpdatePresentedContent();

    private static void OnContentTemplateChanged(
        DependencyObject target, WclDataTemplate? oldValue, WclDataTemplate? newValue) =>
        ((WclContentPresenter)target).UpdatePresentedContent();

    protected virtual UIElement? CreatePresentedContent() => ContentTemplate is not null
        ? ContentTemplate.Build(Content)
        : Content switch
        {
            null => null,
            UIElement visual => visual,
            _ => new WclTextBlock { Text = Content.ToString() ?? string.Empty }
        };

    protected void RefreshPresentedContent() => UpdatePresentedContent();

    private void UpdatePresentedContent()
    {
        var next = CreatePresentedContent();
        var previous = _presentedContent;

        // Validate and commit visual ownership before disposing the previous subtree.
        // ReplaceVisualChild rejects self-parenting, cycles, and already-parented visuals;
        // those failures must leave the currently presented subtree fully functional.
        ReplaceVisualChild(previous, next);
        _presentedContent = next;
        if (!ReferenceEquals(previous, next) && previous is FrameworkElement previousContent)
            previousContent.DisposeBindingsRecursively();
        InvalidateMeasure();
        NotifyStateChanged();
    }
}


/// <summary>Detects recursive template factory invocation without relying on the call stack.</summary>
internal static class WclTemplateBuildGuard
{
    private const int MaximumBuildDepth = 128;
    private static readonly AsyncLocal<HashSet<object>?> ActiveTemplates = new();
    private static readonly AsyncLocal<int> BuildDepth = new();

    public static IDisposable Enter(object template)
    {
        var active = ActiveTemplates.Value ??= new HashSet<object>(ReferenceEqualityComparer.Instance);
        if (BuildDepth.Value >= MaximumBuildDepth || !active.Add(template))
            throw new InvalidOperationException("Recursive WCL template construction or maximum template depth exceeded.");
        BuildDepth.Value++;
        return new Scope(template, active);
    }

    private sealed class Scope(object template, HashSet<object> active) : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            active.Remove(template);
            BuildDepth.Value--;
            if (BuildDepth.Value == 0) ActiveTemplates.Value = null;
        }
    }
}
