namespace Wcl.Runtime;

/// <summary>Mutable, single-owner collection of Grid row or column definitions.</summary>
public sealed class WclGridDefinitionCollection<T> : IReadOnlyList<T> where T : WclGridDefinition
{
    private readonly List<T> _items = new();
    private readonly Action _changed;
    private readonly Action _ensureMutable;
    internal WclGridDefinitionCollection(Action changed, Action ensureMutable)
    {
        _changed = changed;
        _ensureMutable = ensureMutable;
    }
    internal void EnsureCanMutate() => _ensureMutable();
    internal void NotifyChanged() => _changed();
    /// <summary>Gets the number of definitions in the collection.</summary>
    public int Count => _items.Count;
    /// <summary>Gets or replaces a definition at the specified index.</summary>
    public T this[int index]
    {
        get => _items[index];
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(_items[index], value)) return;
            EnsureCanMutate();
            if (value.Owner is not null) throw new InvalidOperationException("A Grid definition can belong to only one collection.");
            _items[index].Owner = null;
            value.Owner = this;
            _items[index] = value;
            _changed();
        }
    }
    /// <summary>Adds a definition to the end of the collection.</summary>
    public void Add(T item)
    {
        EnsureCanMutate();
        ArgumentNullException.ThrowIfNull(item);
        if (item.Owner is not null) throw new InvalidOperationException("A Grid definition can belong to only one collection.");
        item.Owner = this;
        _items.Add(item);
        _changed();
    }
    /// <summary>Inserts a definition at the specified index.</summary>
    public void Insert(int index, T item)
    {
        EnsureCanMutate();
        ArgumentNullException.ThrowIfNull(item);
        if (item.Owner is not null) throw new InvalidOperationException("A Grid definition can belong to only one collection.");
        item.Owner = this;
        _items.Insert(index, item);
        _changed();
    }
    /// <summary>Removes a definition if it is present.</summary>
    public bool Remove(T item)
    {
        if (!_items.Contains(item)) return false;
        EnsureCanMutate();
        _items.Remove(item);
        item.Owner = null;
        _changed();
        return true;
    }
    /// <summary>Removes the definition at the specified index.</summary>
    public void RemoveAt(int index)
    {
        EnsureCanMutate();
        var item = _items[index];
        _items.RemoveAt(index);
        item.Owner = null;
        _changed();
    }
    /// <summary>Removes all definitions.</summary>
    public void Clear()
    {
        if (_items.Count == 0) return;
        EnsureCanMutate();
        foreach (var item in _items) item.Owner = null;
        _items.Clear();
        _changed();
    }
    /// <summary>Returns a snapshot enumerator so mutations cannot alter an active iteration.</summary>
    public IEnumerator<T> GetEnumerator() => _items.ToArray().AsEnumerable().GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
