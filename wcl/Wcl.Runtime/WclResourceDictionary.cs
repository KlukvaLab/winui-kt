namespace Wcl.Runtime;

/// <summary>A backend-neutral keyed resource store with deterministic merged-dictionary lookup.</summary>
public sealed class WclResourceDictionary
{
    private readonly Dictionary<string, object> _entries = new(StringComparer.Ordinal);
    private readonly List<WclResourceDictionary> _merged = new();
    private readonly Dictionary<WclThemeVariant, WclResourceDictionary> _themeDictionaries = new();

    /// <summary>Raised after an entry or merged-dictionary collection changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the number of local keyed entries.</summary>
    public int Count => _entries.Count;

    /// <summary>Gets merged dictionaries in declaration order.</summary>
    public IReadOnlyList<WclResourceDictionary> MergedDictionaries => _merged.AsReadOnly();

    /// <summary>Gets theme dictionaries keyed by theme variant.</summary>
    public IReadOnlyDictionary<WclThemeVariant, WclResourceDictionary> ThemeDictionaries =>
        new System.Collections.ObjectModel.ReadOnlyDictionary<WclThemeVariant, WclResourceDictionary>(_themeDictionaries);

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

    /// <summary>Looks up a key using the Default theme.</summary>
    public bool TryGetValue(string key, out object? value) => TryGetValue(key, WclThemeVariant.Default, out value);

    /// <summary>Looks up local, selected-theme, Default-theme, then merged resources.</summary>
    public bool TryGetValue(string key, WclThemeVariant theme, out object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!Enum.IsDefined(theme)) throw new ArgumentOutOfRangeException(nameof(theme));
        if (_entries.TryGetValue(key, out var local)) { value = local; return true; }
        if (theme != WclThemeVariant.Default && _themeDictionaries.TryGetValue(theme, out var themed) && themed.TryGetValue(key, theme, out value)) return true;
        if (_themeDictionaries.TryGetValue(WclThemeVariant.Default, out var fallback) && fallback.TryGetValue(key, WclThemeVariant.Default, out value)) return true;
        for (var index = _merged.Count - 1; index >= 0; index--)
            if (_merged[index].TryGetValue(key, theme, out value)) return true;
        value = null;
        return false;
    }

    /// <summary>Adds or replaces the dictionary for a theme variant.</summary>
    public void SetThemeDictionary(WclThemeVariant theme, WclResourceDictionary dictionary)
    {
        if (!Enum.IsDefined(theme)) throw new ArgumentOutOfRangeException(nameof(theme));
        ArgumentNullException.ThrowIfNull(dictionary);
        if (ReferenceEquals(dictionary, this) || dictionary.ContainsDictionary(this, new HashSet<WclResourceDictionary>(ReferenceEqualityComparer.Instance)))
            throw new InvalidOperationException("Adding this theme dictionary would create a resource lookup cycle.");
        if (_themeDictionaries.TryGetValue(theme, out var previous))
        {
            if (ReferenceEquals(previous, dictionary)) return;
            if (_merged.Any(candidate => ReferenceEquals(candidate, dictionary)) || _themeDictionaries.Any(pair => pair.Key != theme && ReferenceEquals(pair.Value, dictionary)))
                throw new InvalidOperationException("A resource dictionary instance cannot be attached more than once.");
            previous.Changed -= OnMergedDictionaryChanged;
        }
        else if (_merged.Any(candidate => ReferenceEquals(candidate, dictionary)) || _themeDictionaries.Values.Any(candidate => ReferenceEquals(candidate, dictionary)))
            throw new InvalidOperationException("A resource dictionary instance cannot be attached more than once.");
        _themeDictionaries[theme] = dictionary;
        dictionary.Changed += OnMergedDictionaryChanged;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Removes the dictionary associated with a theme variant.</summary>
    public bool RemoveThemeDictionary(WclThemeVariant theme)
    {
        if (!_themeDictionaries.Remove(theme, out var dictionary)) return false;
        dictionary.Changed -= OnMergedDictionaryChanged;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Looks up a resource using the Default theme or throws when the key is not present.</summary>
    public object Get(string key) => Get(key, WclThemeVariant.Default);

    /// <summary>Looks up a resource using the specified theme or throws when the key is not present.</summary>
    public object Get(string key, WclThemeVariant theme) =>
        TryGetValue(key, theme, out var value)
            ? value!
            : throw new KeyNotFoundException($"Resource '{key}' was not found in this dictionary.");

    /// <summary>Adds a merged dictionary, rejecting duplicate instances, self-merges and cycles.</summary>
    public void AddMergedDictionary(WclResourceDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        if (_merged.Any(candidate => ReferenceEquals(candidate, dictionary)) || _themeDictionaries.Values.Any(candidate => ReferenceEquals(candidate, dictionary)))
            throw new InvalidOperationException("The same resource dictionary cannot be attached more than once.");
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
        if (_merged.Any(candidate => ReferenceEquals(candidate, target)) || _themeDictionaries.Values.Any(candidate => ReferenceEquals(candidate, target)))
            return true;
        return _merged.Concat(_themeDictionaries.Values).Any(candidate => candidate.ContainsDictionary(target, visited));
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
