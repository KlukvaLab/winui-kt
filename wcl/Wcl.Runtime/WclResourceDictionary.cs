namespace Wcl.Runtime;

/// <summary>A backend-neutral keyed resource store with deterministic merged-dictionary lookup.</summary>
public sealed class WclResourceDictionary
{
    private readonly Dictionary<string, object> _entries = new(StringComparer.Ordinal);
    private readonly List<WclResourceDictionary> _merged = new();

    /// <summary>Raised after an entry or merged-dictionary collection changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the number of local keyed entries.</summary>
    public int Count => _entries.Count;

    /// <summary>Gets merged dictionaries in declaration order.</summary>
    public IReadOnlyList<WclResourceDictionary> MergedDictionaries => _merged.AsReadOnly();

    /// <summary>Adds a new local resource. Duplicate keys are rejected.</summary>
    public void Add(string key, object value)
    {
        ValidateKeyAndValue(key, value);
        _entries.Add(key, value);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Adds or replaces a local resource.</summary>
    public void Set(string key, object value)
    {
        ValidateKeyAndValue(key, value);
        if (_entries.TryGetValue(key, out var current) && ReferenceEquals(current, value))
            return;
        _entries[key] = value;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Removes a local resource without modifying merged dictionaries.</summary>
    public bool Remove(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!_entries.Remove(key))
            return false;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Looks up a key locally, then in merged dictionaries from last to first.</summary>
    public bool TryGetValue(string key, out object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (_entries.TryGetValue(key, out var local))
        {
            value = local;
            return true;
        }

        for (var index = _merged.Count - 1; index >= 0; index--)
        {
            if (_merged[index].TryGetValue(key, out value))
                return true;
        }

        value = null;
        return false;
    }

    /// <summary>Looks up a resource or throws when the key is not present.</summary>
    public object Get(string key) =>
        TryGetValue(key, out var value)
            ? value!
            : throw new KeyNotFoundException($"Resource '{key}' was not found in this dictionary.");

    /// <summary>Adds a merged dictionary, rejecting duplicate instances, self-merges and cycles.</summary>
    public void AddMergedDictionary(WclResourceDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        if (_merged.Any(candidate => ReferenceEquals(candidate, dictionary)))
            throw new InvalidOperationException("The same resource dictionary cannot be merged more than once.");
        if (ReferenceEquals(dictionary, this) ||
            dictionary.ContainsDictionary(this, new HashSet<WclResourceDictionary>(ReferenceEqualityComparer.Instance)))
            throw new InvalidOperationException("Merging this dictionary would create a resource lookup cycle.");

        _merged.Add(dictionary);
        dictionary.Changed += OnMergedDictionaryChanged;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Removes a merged dictionary instance.</summary>
    public bool RemoveMergedDictionary(WclResourceDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        var index = _merged.FindIndex(candidate => ReferenceEquals(candidate, dictionary));
        if (index < 0)
            return false;
        _merged.RemoveAt(index);
        dictionary.Changed -= OnMergedDictionaryChanged;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private bool ContainsDictionary(WclResourceDictionary target, HashSet<WclResourceDictionary> visited)
    {
        if (!visited.Add(this))
            return false;
        if (_merged.Any(candidate => ReferenceEquals(candidate, target)))
            return true;
        return _merged.Any(candidate => candidate.ContainsDictionary(target, visited));
    }

    private static void ValidateKeyAndValue(string key, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
    }

    private void OnMergedDictionaryChanged(object? sender, EventArgs args) =>
        Changed?.Invoke(this, EventArgs.Empty);
}


/// <summary>A backend-neutral solid brush resource represented by its source color value.</summary>
public sealed record WclSolidColorBrush(string Color);
