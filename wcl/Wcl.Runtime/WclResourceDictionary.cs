namespace Wcl.Runtime;

/// <summary>A backend-neutral keyed resource store with deterministic merged and theme lookup.</summary>
public sealed class WclResourceDictionary
{
    private readonly Dictionary<string, object> _entries = new(StringComparer.Ordinal);
    private readonly List<WclResourceDictionary> _merged = new();
    private readonly Dictionary<WclTheme, WclResourceDictionary> _themeDictionaries = new();

    /// <summary>Raised after an entry, merged dictionary, or theme dictionary changes.</summary>
    public event EventHandler? Changed;
    /// <summary>Gets the number of local keyed entries.</summary>
    public int Count => _entries.Count;
    /// <summary>Gets merged dictionaries in declaration order.</summary>
    public IReadOnlyList<WclResourceDictionary> MergedDictionaries => _merged.AsReadOnly();
    /// <summary>Gets the theme dictionaries currently registered on this dictionary.</summary>
    public IReadOnlyDictionary<WclTheme, WclResourceDictionary> ThemeDictionaries =>
        new System.Collections.ObjectModel.ReadOnlyDictionary<WclTheme, WclResourceDictionary>(_themeDictionaries);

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
        if (_entries.TryGetValue(key, out var current) && ReferenceEquals(current, value)) return;
        _entries[key] = value;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Removes a local resource without modifying merged or theme dictionaries.</summary>
    public bool Remove(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!_entries.Remove(key)) return false;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Looks up a key locally, then in merged dictionaries from last to first, without a theme.</summary>
    public bool TryGetValue(string key, out object? value) => TryGetValue(key, WclTheme.Default, out value);

    /// <summary>
    /// Looks up a key using local entries, the matching theme dictionary, the Default theme dictionary,
    /// and then merged dictionaries from last to first. The same theme is passed into nested dictionaries.
    /// </summary>
    public bool TryGetValue(string key, WclTheme theme, out object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!Enum.IsDefined(theme)) throw new ArgumentOutOfRangeException(nameof(theme));

        var pending = new Stack<(WclResourceDictionary Dictionary, WclTheme Theme)>();
        var visited = new HashSet<(WclResourceDictionary Dictionary, WclTheme Theme)>();
        pending.Push((this, theme));
        while (pending.TryPop(out var current))
        {
            var dictionary = current.Dictionary;
            if (!visited.Add((dictionary, current.Theme))) continue;
            if (dictionary._entries.TryGetValue(key, out value)) return true;

            // Push in reverse lookup order so the stack preserves theme and merge precedence.
            for (var index = 0; index < dictionary._merged.Count; index++)
                pending.Push((dictionary._merged[index], current.Theme));

            if (dictionary._themeDictionaries.TryGetValue(WclTheme.Default, out var fallback) &&
                (current.Theme == WclTheme.Default ||
                 !dictionary._themeDictionaries.TryGetValue(current.Theme, out var selected) ||
                 !ReferenceEquals(fallback, selected)))
                pending.Push((fallback, WclTheme.Default));

            if (current.Theme != WclTheme.Default &&
                dictionary._themeDictionaries.TryGetValue(current.Theme, out var themed))
                pending.Push((themed, current.Theme));
        }

        value = null;
        return false;
    }

    /// <summary>Looks up a resource or throws when the key is not present.</summary>
    public object Get(string key) =>
        TryGetValue(key, out var value) ? value! :
            throw new KeyNotFoundException($"Resource '{key}' was not found in this dictionary.");

    /// <summary>Looks up a theme-aware resource or throws when the key is not present.</summary>
    public object Get(string key, WclTheme theme) =>
        TryGetValue(key, theme, out var value) ? value! :
            throw new KeyNotFoundException($"Resource '{key}' was not found for theme '{theme}'.");

    /// <summary>Adds or replaces the dictionary for a theme. Default acts as the fallback theme.</summary>
    public void SetThemeDictionary(WclTheme theme, WclResourceDictionary dictionary)
    {
        if (!Enum.IsDefined(theme)) throw new ArgumentOutOfRangeException(nameof(theme));
        ArgumentNullException.ThrowIfNull(dictionary);
        if (_themeDictionaries.TryGetValue(theme, out var current) && ReferenceEquals(current, dictionary)) return;
        EnsureCanAttach(dictionary);
        if (_themeDictionaries.TryGetValue(theme, out current)) current.Changed -= OnNestedDictionaryChanged;
        _themeDictionaries[theme] = dictionary;
        dictionary.Changed += OnNestedDictionaryChanged;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Removes the dictionary registered for a theme.</summary>
    public bool RemoveThemeDictionary(WclTheme theme)
    {
        if (!Enum.IsDefined(theme)) throw new ArgumentOutOfRangeException(nameof(theme));
        if (!_themeDictionaries.Remove(theme, out var dictionary)) return false;
        dictionary.Changed -= OnNestedDictionaryChanged;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Adds a merged dictionary, rejecting duplicate instances, self-merges and cycles.</summary>
    public void AddMergedDictionary(WclResourceDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        EnsureCanAttach(dictionary);
        _merged.Add(dictionary);
        dictionary.Changed += OnNestedDictionaryChanged;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Removes a merged dictionary instance.</summary>
    public bool RemoveMergedDictionary(WclResourceDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        var index = _merged.FindIndex(candidate => ReferenceEquals(candidate, dictionary));
        if (index < 0) return false;
        _merged.RemoveAt(index);
        dictionary.Changed -= OnNestedDictionaryChanged;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void EnsureCanAttach(WclResourceDictionary dictionary)
    {
        if (ReferenceEquals(dictionary, this) ||
            dictionary.ContainsDictionary(this, new HashSet<WclResourceDictionary>(ReferenceEqualityComparer.Instance)))
            throw new InvalidOperationException("Merging this dictionary would create a resource lookup cycle.");
        if (_merged.Any(candidate => ReferenceEquals(candidate, dictionary)) ||
            _themeDictionaries.Values.Any(candidate => ReferenceEquals(candidate, dictionary)))
            throw new InvalidOperationException("The same resource dictionary cannot be attached more than once.");
    }

    private bool ContainsDictionary(WclResourceDictionary target, HashSet<WclResourceDictionary> visited)
    {
        var pending = new Stack<WclResourceDictionary>();
        pending.Push(this);
        while (pending.TryPop(out var current))
        {
            if (!visited.Add(current)) continue;
            if (ReferenceEquals(current, target)) return true;
            foreach (var merged in current._merged) pending.Push(merged);
            foreach (var themed in current._themeDictionaries.Values) pending.Push(themed);
        }
        return false;
    }

    private static void ValidateKeyAndValue(string key, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
    }

    private void OnNestedDictionaryChanged(object? sender, EventArgs args) =>
        Changed?.Invoke(this, EventArgs.Empty);
}

/// <summary>A backend-neutral solid brush resource represented by its source color value.</summary>
public sealed record WclSolidColorBrush(string Color);
