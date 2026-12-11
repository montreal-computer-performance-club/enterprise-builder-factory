using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

[SuppressMessage(
    "Naming",
    "CA1710:Identifiers should have correct suffix",
    Justification = "Builder pattern naming matching ListBuilder and ImmutableDictionary.Builder."
)]
public sealed class DictionaryBuilder<TKey, TValue>
    : IDictionary<TKey, TValue>,
        IReadOnlyDictionary<TKey, TValue>
    where TKey : notnull
{
    private readonly Dictionary<TKey, TValue> _entries;

    public DictionaryBuilder()
        : this(comparer: null) { }

    public DictionaryBuilder(IEqualityComparer<TKey>? comparer)
    {
        _entries = new Dictionary<TKey, TValue>(comparer);
    }

    public DictionaryBuilder(
        IEnumerable<KeyValuePair<TKey, TValue>> source,
        IEqualityComparer<TKey>? comparer = null
    )
    {
        ArgumentNullException.ThrowIfNull(source);

        var effectiveComparer = comparer ?? (source as Dictionary<TKey, TValue>)?.Comparer;

        if (source is ICollection<KeyValuePair<TKey, TValue>> collection)
        {
            _entries = new Dictionary<TKey, TValue>(collection.Count, effectiveComparer);
        }
        else if (source is IReadOnlyCollection<KeyValuePair<TKey, TValue>> readOnlyCollection)
        {
            _entries = new Dictionary<TKey, TValue>(readOnlyCollection.Count, effectiveComparer);
        }
        else
        {
            _entries = new Dictionary<TKey, TValue>(effectiveComparer);
        }

        foreach (var pair in source)
        {
            _entries[pair.Key] = pair.Value;
        }
    }

    public IEqualityComparer<TKey> Comparer
    {
        get { return _entries.Comparer; }
    }

    public int Count
    {
        get { return _entries.Count; }
    }

    public bool IsReadOnly
    {
        get { return false; }
    }

    public ICollection<TKey> Keys
    {
        get { return _entries.Keys; }
    }

    IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys
    {
        get { return _entries.Keys; }
    }

    public ICollection<TValue> Values
    {
        get { return _entries.Values; }
    }

    IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values
    {
        get { return _entries.Values; }
    }

    public TValue this[TKey key]
    {
        get { return _entries[key]; }
        set { _entries[key] = value; }
    }

    public DictionaryBuilder<TKey, TValue> Add(TKey key, TValue value)
    {
        _entries.Add(key, value);
        return this;
    }

    void IDictionary<TKey, TValue>.Add(TKey key, TValue value)
    {
        _entries.Add(key, value);
    }

    public void Add(KeyValuePair<TKey, TValue> item)
    {
        ((ICollection<KeyValuePair<TKey, TValue>>)_entries).Add(item);
    }

    public DictionaryBuilder<TKey, TValue> With(TKey key, TValue value)
    {
        _entries[key] = value;
        return this;
    }

    public void Clear()
    {
        _entries.Clear();
    }

    public bool Contains(KeyValuePair<TKey, TValue> item)
    {
        return ((ICollection<KeyValuePair<TKey, TValue>>)_entries).Contains(item);
    }

    public bool ContainsKey(TKey key)
    {
        return _entries.ContainsKey(key);
    }

    public void CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex)
    {
        ((ICollection<KeyValuePair<TKey, TValue>>)_entries).CopyTo(array, arrayIndex);
    }

    public bool Remove(TKey key)
    {
        return _entries.Remove(key);
    }

    public bool Remove(KeyValuePair<TKey, TValue> item)
    {
        return ((ICollection<KeyValuePair<TKey, TValue>>)_entries).Remove(item);
    }

    public bool TryGetValue(TKey key, out TValue value)
    {
        return _entries.TryGetValue(key, out value!);
    }

    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator()
    {
        return _entries.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return _entries.GetEnumerator();
    }
}

[SuppressMessage(
    "Naming",
    "CA1710:Identifiers should have correct suffix",
    Justification = "Builder pattern naming matching ListBuilder and ImmutableDictionary.Builder."
)]
public sealed class DictionaryBuilder<TKey, TSource, TBuilder>
    : IDictionary<TKey, TBuilder>,
        IReadOnlyDictionary<TKey, TBuilder>
    where TKey : notnull
    where TSource : class
    where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
{
    private readonly Dictionary<TKey, BuilderSlot<TSource, TBuilder>> _entries;
    private bool _hasUnpromotedEntries;

    public DictionaryBuilder()
        : this(comparer: null) { }

    public DictionaryBuilder(IEqualityComparer<TKey>? comparer)
    {
        _entries = new Dictionary<TKey, BuilderSlot<TSource, TBuilder>>(comparer);
    }

    public DictionaryBuilder(
        IEnumerable<KeyValuePair<TKey, TSource>> source,
        IEqualityComparer<TKey>? comparer = null
    )
    {
        ArgumentNullException.ThrowIfNull(source);

        var effectiveComparer = comparer ?? (source as Dictionary<TKey, TSource>)?.Comparer;

        if (source is ICollection<KeyValuePair<TKey, TSource>> collection)
        {
            _entries = new Dictionary<TKey, BuilderSlot<TSource, TBuilder>>(
                collection.Count,
                effectiveComparer
            );
        }
        else if (source is IReadOnlyCollection<KeyValuePair<TKey, TSource>> readOnlyCollection)
        {
            _entries = new Dictionary<TKey, BuilderSlot<TSource, TBuilder>>(
                readOnlyCollection.Count,
                effectiveComparer
            );
        }
        else
        {
            _entries = new Dictionary<TKey, BuilderSlot<TSource, TBuilder>>(effectiveComparer);
        }

        foreach (var pair in source)
        {
            _entries[pair.Key] = pair.Value;
        }

        _hasUnpromotedEntries = _entries.Count > 0;
    }

    public IEqualityComparer<TKey> Comparer
    {
        get { return _entries.Comparer; }
    }

    public int Count
    {
        get { return _entries.Count; }
    }

    public bool IsReadOnly
    {
        get { return false; }
    }

    public ICollection<TKey> Keys
    {
        get { return _entries.Keys; }
    }

    IEnumerable<TKey> IReadOnlyDictionary<TKey, TBuilder>.Keys
    {
        get { return _entries.Keys; }
    }

    public ICollection<TBuilder> Values
    {
        get { return GetPromotedValues(); }
    }

    IEnumerable<TBuilder> IReadOnlyDictionary<TKey, TBuilder>.Values
    {
        get { return GetPromotedValues(); }
    }

    public TBuilder this[TKey key]
    {
        get
        {
            var slot = _entries[key];
            return PromoteSlot(key, slot);
        }
        set { _entries[key] = value; }
    }

    [OverloadResolutionPriority(1)]
    public DictionaryBuilder<TKey, TSource, TBuilder> Add(TKey key, TBuilder value)
    {
        _entries.Add(key, value);
        return this;
    }

    public DictionaryBuilder<TKey, TSource, TBuilder> Add(TKey key, TSource value)
    {
        _entries.Add(key, value);
        _hasUnpromotedEntries = true;
        return this;
    }

    void IDictionary<TKey, TBuilder>.Add(TKey key, TBuilder value)
    {
        _entries.Add(key, value);
    }

    public void Add(KeyValuePair<TKey, TBuilder> item)
    {
        ((ICollection<KeyValuePair<TKey, BuilderSlot<TSource, TBuilder>>>)_entries).Add(
            new KeyValuePair<TKey, BuilderSlot<TSource, TBuilder>>(item.Key, item.Value)
        );
    }

    [OverloadResolutionPriority(1)]
    public DictionaryBuilder<TKey, TSource, TBuilder> With(TKey key, TBuilder value)
    {
        _entries[key] = value;
        return this;
    }

    public DictionaryBuilder<TKey, TSource, TBuilder> With(TKey key, TSource value)
    {
        _entries[key] = value;
        _hasUnpromotedEntries = true;
        return this;
    }

    public DictionaryBuilder<TKey, TSource, TBuilder> With(TKey key, Action<TBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        if (_entries.TryGetValue(key, out var slot))
        {
            switch (slot)
            {
                case TBuilder existingBuilder:
                    configure(existingBuilder);
                    return this;
                case TSource existingSource:
                    var promoted = TBuilder.Create(existingSource);
                    _entries[key] = promoted;
                    configure(promoted);
                    return this;
            }
        }

        var created = TBuilder.Create();
        _entries[key] = created;
        configure(created);
        return this;
    }

    public void Clear()
    {
        _entries.Clear();
        _hasUnpromotedEntries = false;
    }

    public bool Contains(KeyValuePair<TKey, TBuilder> item)
    {
        return TryGetValue(item.Key, out var value)
            && EqualityComparer<TBuilder>.Default.Equals(value, item.Value);
    }

    public bool ContainsKey(TKey key)
    {
        return _entries.ContainsKey(key);
    }

    public void CopyTo(KeyValuePair<TKey, TBuilder>[] array, int arrayIndex)
    {
        ArgumentNullException.ThrowIfNull(array);
        ArgumentOutOfRangeException.ThrowIfNegative(arrayIndex);

        if (array.Length - arrayIndex < _entries.Count)
        {
            throw new ArgumentException("Destination array is not long enough.");
        }

        PromoteAll();
        var i = arrayIndex;
        foreach (var pair in _entries)
        {
            array[i++] = new KeyValuePair<TKey, TBuilder>(
                pair.Key,
                pair.Value is TBuilder builder ? builder : null!
            );
        }
    }

    public bool Remove(TKey key)
    {
        return _entries.Remove(key);
    }

    public bool Remove(KeyValuePair<TKey, TBuilder> item)
    {
        if (!Contains(item))
        {
            return false;
        }

        return _entries.Remove(item.Key);
    }

    public bool TryGetValue(TKey key, out TBuilder value)
    {
        if (_entries.TryGetValue(key, out var slot))
        {
            value = PromoteSlot(key, slot);
            return true;
        }

        value = default!;
        return false;
    }

    public IEnumerator<KeyValuePair<TKey, TBuilder>> GetEnumerator()
    {
        PromoteAll();
        foreach (var pair in _entries)
        {
            yield return new KeyValuePair<TKey, TBuilder>(
                pair.Key,
                pair.Value is TBuilder builder ? builder : null!
            );
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    private TBuilder PromoteSlot(TKey key, BuilderSlot<TSource, TBuilder> slot)
    {
        switch (slot)
        {
            case TBuilder builder:
                return builder;
            case TSource source:
                var promoted = TBuilder.Create(source);
                _entries[key] = promoted;
                return promoted;
            case null:
                return null!;
        }
    }

    private void PromoteAll()
    {
        if (!_hasUnpromotedEntries)
        {
            return;
        }

        List<TKey>? keysToPromote = null;
        foreach (var pair in _entries)
        {
            if (pair.Value is TSource)
            {
                (keysToPromote ??= []).Add(pair.Key);
            }
        }

        if (keysToPromote is not null)
        {
            foreach (var key in keysToPromote)
            {
                if (_entries[key] is TSource source)
                {
                    _entries[key] = TBuilder.Create(source);
                }
            }
        }

        _hasUnpromotedEntries = false;
    }

    private List<TBuilder> GetPromotedValues()
    {
        PromoteAll();
        var values = new List<TBuilder>(_entries.Count);
        foreach (var pair in _entries)
        {
            values.Add(pair.Value is TBuilder builder ? builder : null!);
        }

        return values;
    }
}
