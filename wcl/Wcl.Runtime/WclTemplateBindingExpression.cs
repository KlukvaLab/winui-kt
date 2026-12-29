namespace Wcl.Runtime;

/// <summary>A one-way, allow-listed binding from a templated control to its template visual.</summary>
public sealed class WclTemplateBindingExpression : IDisposable
{
    private readonly WclControl _source;
    private readonly FrameworkElement _target;
    private readonly Action<object?> _apply;
    private bool _disposed;

    private WclTemplateBindingExpression(WclControl source, FrameworkElement target, Action<object?> apply)
    {
        _source = source;
        _target = target;
        _apply = apply;
        _source.StateChanged += OnSourceChanged;
        UpdateTarget();
    }

    public static WclTemplateBindingExpression Bind(
        WclControl source, FrameworkElement target, string path, Action<object?> apply)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(apply);
        if (path != "Content")
            throw new ArgumentException("Only TemplateBinding to Content is supported in this WCL subset.", nameof(path));
        var expression = new WclTemplateBindingExpression(source, target, apply);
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

    private void OnSourceChanged(object? sender, EventArgs args) => UpdateTarget();
    private void UpdateTarget()
    {
        if (!_disposed) _apply(_source.Content);
    }
}
