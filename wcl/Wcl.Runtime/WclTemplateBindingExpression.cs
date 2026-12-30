namespace Wcl.Runtime;

/// <summary>A one-way, allow-listed binding from a templated control to its template visual.</summary>
public sealed class WclTemplateBindingExpression : IDisposable
{
    private readonly WclControl _source;
    private readonly FrameworkElement _target;
    private readonly Func<object?> _read;
    private readonly Action<object?> _apply;
    private bool _disposed;

    private WclTemplateBindingExpression(
        WclControl source,
        FrameworkElement target,
        Func<object?> read,
        Action<object?> apply)
    {
        _source = source;
        _target = target;
        _read = read;
        _apply = apply;
        _source.StateChanged += OnSourceChanged;
        try
        {
            UpdateTarget();
        }
        catch
        {
            // A failed initial target application must not leave the source holding
            // an expression that was never registered with the target element.
            _disposed = true;
            _source.StateChanged -= OnSourceChanged;
            throw;
        }
    }

    public static WclTemplateBindingExpression Bind(
        WclControl source, FrameworkElement target, string path, Action<object?> apply)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(apply);

        Func<object?> read = path switch
        {
            nameof(WclContentPresenter.Content) => () => source.Content,
            nameof(WclContentControl.Padding) => () => source.Padding,
            nameof(FrameworkElement.Width) => () => source.Width,
            nameof(FrameworkElement.Height) => () => source.Height,
            nameof(FrameworkElement.Margin) => () => source.Margin,
            nameof(FrameworkElement.HorizontalAlignment) => () => source.HorizontalAlignment,
            nameof(FrameworkElement.VerticalAlignment) => () => source.VerticalAlignment,
            nameof(FrameworkElement.Visibility) => () => source.Visibility,
            nameof(FrameworkElement.IsEnabled) => () => source.IsEnabled,
            nameof(FrameworkElement.Opacity) => () => source.Opacity,
            nameof(FrameworkElement.Focusable) => () => source.Focusable,
            nameof(FrameworkElement.TabIndex) => () => source.TabIndex,
            "AutomationProperties.Name" => () => source.AutomationName,
            "AutomationProperties.HelpText" => () => source.AutomationHelpText,
            "AutomationProperties.AutomationId" => () => source.AutomationId,
            _ => throw new ArgumentException(
                $"TemplateBinding to '{path}' is not supported in this WCL subset.", nameof(path))
        };

        var expression = new WclTemplateBindingExpression(source, target, read, apply);
        target.RegisterBinding(expression);
        return expression;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _source.StateChanged -= OnSourceChanged;
        _target.UnregisterBinding(this);
    }

    private void OnSourceChanged(object? sender, EventArgs args)
    {
        try
        {
            UpdateTarget();
        }
        catch (Exception)
        {
            // Template targets may execute application-defined callbacks. A failed
            // live apply must not escape through the source control's property setter;
            // keep the expression subscribed so a later valid value can recover it.
        }
    }

    private void UpdateTarget()
    {
        if (!_disposed) _apply(_read());
    }
}
