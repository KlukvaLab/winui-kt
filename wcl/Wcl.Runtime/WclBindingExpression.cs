using System.ComponentModel;
using System.Reflection;

namespace Wcl.Runtime;

/// <summary>A one-way binding to a public property path on the effective DataContext.</summary>
public sealed class WclBindingExpression : IDisposable
{
    private readonly FrameworkElement _target;
    private readonly string[] _segments;
    private readonly Action<object?> _apply;
    private readonly List<SourceSubscription?> _subscriptions = new();
    private bool _disposed;

    private WclBindingExpression(FrameworkElement target, string path, Action<object?> apply)
    {
        _target = target;
        Path = path;
        _segments = path.Split('.');
        _apply = apply;
        _target.DataContextChanged += OnDataContextChanged;
        RefreshPath();
    }

    /// <summary>Gets the normalized property path used by this expression.</summary>
    public string Path { get; }

    /// <summary>Creates and registers a one-way binding expression.</summary>
    public static WclBindingExpression Bind(FrameworkElement target, string path, Action<object?> apply)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(apply);
        if (!IsValidPath(path))
            throw new ArgumentException("Binding paths must contain dot-separated public property names.", nameof(path));

        var expression = new WclBindingExpression(target, path, apply);
        target.RegisterBinding(expression);
        return expression;
    }

    /// <summary>Releases all source and target subscriptions.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _target.DataContextChanged -= OnDataContextChanged;
        ClearSubscriptions();
        _target.UnregisterBinding(this);
    }

    private static bool IsValidPath(string path)
    {
        foreach (var segment in path.Split('.'))
        {
            if (segment.Length == 0 || !(char.IsLetter(segment[0]) || segment[0] == '_') ||
                segment.Skip(1).Any(c => !(char.IsLetterOrDigit(c) || c == '_')))
                return false;
        }
        return true;
    }

    private void OnDataContextChanged(object? sender, WclDataContextChangedEventArgs args) => RefreshPath();

    private void OnSourcePropertyChanged(int index, PropertyChangedEventArgs args)
    {
        if (_disposed) return;
        if (!string.IsNullOrEmpty(args.PropertyName) &&
            !string.Equals(args.PropertyName, _segments[index], StringComparison.Ordinal))
            return;
        RefreshPath(index);
    }

    private void RefreshPath(int changedSegment = 0)
    {
        if (_disposed) return;
        ClearSubscriptionsFrom(changedSegment);

        object? current = changedSegment == 0 ? _target.DataContext : GetValueAt(changedSegment - 1);
        for (var index = changedSegment; index < _segments.Length; index++)
        {
            if (current is null)
            {
                _apply(null);
                return;
            }

            EnsureSubscriptionSlot(index);
            if (current is INotifyPropertyChanged notifying)
            {
                var segmentIndex = index;
                PropertyChangedEventHandler handler = (_, args) => OnSourcePropertyChanged(segmentIndex, args);
                _subscriptions[index] = new SourceSubscription(notifying, handler);
                notifying.PropertyChanged += handler;
            }

            var property = current.GetType().GetProperty(_segments[index], BindingFlags.Instance | BindingFlags.Public);
            if (property?.GetMethod is not { IsPublic: true } || property.GetIndexParameters().Length != 0)
            {
                _apply(null);
                return;
            }

            current = property.GetValue(current);
        }

        _apply(current);
    }

    private object? GetValueAt(int segmentIndex)
    {
        object? current = _target.DataContext;
        for (var index = 0; index <= segmentIndex && current is not null; index++)
        {
            var property = current.GetType().GetProperty(_segments[index], BindingFlags.Instance | BindingFlags.Public);
            if (property?.GetMethod is not { IsPublic: true } || property.GetIndexParameters().Length != 0)
                return null;
            current = property.GetValue(current);
        }
        return current;
    }

    private void EnsureSubscriptionSlot(int index)
    {
        while (_subscriptions.Count <= index) _subscriptions.Add(null);
    }

    private void ClearSubscriptionsFrom(int index)
    {
        for (var i = index; i < _subscriptions.Count; i++)
        {
            if (_subscriptions[i] is { } subscription)
                subscription.Source.PropertyChanged -= subscription.Handler;
            _subscriptions[i] = null;
        }
    }

    private void ClearSubscriptions()
    {
        ClearSubscriptionsFrom(0);
        _subscriptions.Clear();
    }

    private sealed record SourceSubscription(
        INotifyPropertyChanged Source,
        PropertyChangedEventHandler Handler);
}
