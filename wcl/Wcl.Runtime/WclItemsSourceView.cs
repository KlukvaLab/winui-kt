using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;

namespace Wcl.Runtime;

public sealed class WclItemsSourceViewChangedEventArgs(
    IReadOnlyList<object?> previousItems, IReadOnlyList<object?> currentItems) : EventArgs
{
    public IReadOnlyList<object?> PreviousItems { get; } = previousItems;
    public IReadOnlyList<object?> CurrentItems { get; } = currentItems;
}

/// <summary>
/// Backend-neutral snapshot and display projection for controls backed by ItemsSource.
/// Selection and control-specific item wrappers remain the responsibility of each control.
/// The view is thread-affine: source replacement, collection notifications, item notifications,
/// and snapshot reads must be serialized by the owning UI thread. Backend dispatch protects
/// native controls only and does not make this model safe for concurrent access.
/// </summary>
public sealed class WclItemsSourceView
{
    private IEnumerable? _itemsSource;
    private INotifyCollectionChanged? _observedSource;
    private readonly HashSet<INotifyPropertyChanged> _observedItems = new(ReferenceEqualityComparer.Instance);
    private IReadOnlyList<object?> _sourceItems = Array.Empty<object?>();
    private IReadOnlyList<string> _displayValues = Array.Empty<string>();
    private string _displayMemberPath = string.Empty;
    private const int MaximumSnapshotItems = 100_000;

    public event EventHandler<WclItemsSourceViewChangedEventArgs>? Changed;

    public IEnumerable? ItemsSource
    {
        get => _itemsSource;
        set
        {
            if (ReferenceEquals(_itemsSource, value)) return;
            if (_observedSource is not null) _observedSource.CollectionChanged -= OnCollectionChanged;
            _itemsSource = value;
            _observedSource = value as INotifyCollectionChanged;
            if (_observedSource is not null) _observedSource.CollectionChanged += OnCollectionChanged;
            Refresh();
        }
    }

    public string DisplayMemberPath
    {
        get => _displayMemberPath;
        set
        {
            value ??= string.Empty;
            if (string.Equals(_displayMemberPath, value, StringComparison.Ordinal)) return;
            _displayMemberPath = value;
            Refresh();
        }
    }

    public IReadOnlyList<object?> SourceItems => _sourceItems;
    public IReadOnlyList<string> DisplayValues => _displayValues;

    /// <summary>Replaces the current source with a static snapshot and detaches collection notifications.</summary>
    public void SetStaticItems(IEnumerable<object?> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (_observedSource is not null) _observedSource.CollectionChanged -= OnCollectionChanged;
        _observedSource = null;
        _itemsSource = null;
        SetSnapshot(items);
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args) => Refresh();

    private void Refresh() => SetSnapshot(_itemsSource is null ? Array.Empty<object?>() : _itemsSource.Cast<object?>());

    private void SetSnapshot(IEnumerable<object?> items)
    {
        object?[] source;
        try
        {
            var snapshot = new List<object?>();
            foreach (var item in items)
            {
                if (snapshot.Count >= MaximumSnapshotItems)
                    return;
                snapshot.Add(item);
            }
            source = snapshot.ToArray();
        }
        catch (Exception)
        {
            // Enumerators belong to application code and may throw or mutate while
            // being read. Keep the last known-good snapshot instead of propagating.
            return;
        }

        foreach (var item in _observedItems)
            item.PropertyChanged -= OnItemPropertyChanged;
        _observedItems.Clear();
        foreach (var item in source.OfType<INotifyPropertyChanged>())
        {
            if (_observedItems.Add(item))
                item.PropertyChanged += OnItemPropertyChanged;
        }

        var previous = _sourceItems;
        _sourceItems = Array.AsReadOnly(source);
        _displayValues = Array.AsReadOnly(source.Select(ResolveDisplayValue).ToArray());
        Changed?.Invoke(this, new WclItemsSourceViewChangedEventArgs(previous, _sourceItems));
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs args) => Refresh();

    private string ResolveDisplayValue(object? item)
    {
        if (item is null) return string.Empty;
        if (string.IsNullOrWhiteSpace(_displayMemberPath))
        {
            try { return item.ToString() ?? string.Empty; }
            catch (Exception) { return string.Empty; }
        }

        var segments = _displayMemberPath.Split('.');
        if (_displayMemberPath.Length > 2_048 || segments.Length > 32 ||
            segments.Any(segment => segment.Length == 0))
            return string.Empty;

        object? value = item;
        foreach (var segment in segments)
        {
            if (value is null) break;
            var property = value.GetType().GetProperty(segment, BindingFlags.Instance | BindingFlags.Public);
            if (property?.GetMethod is not { IsPublic: true } || property.GetIndexParameters().Length != 0)
                return string.Empty;
            try
            {
                value = property.GetValue(value);
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
        try { return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty; }
        catch (Exception) { return string.Empty; }
    }
}
