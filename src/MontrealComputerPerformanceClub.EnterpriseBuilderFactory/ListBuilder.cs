using System.Collections;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

[CollectionBuilder(typeof(BuilderCollections), nameof(BuilderCollections.CreateList))]
public sealed class ListBuilder<T> : IList<T>, IReadOnlyList<T>
{
    private readonly List<T> _items;

    // The collection this builder is known to equal: the one it was promoted from, or the last one
    // it built. Any mutation clears it.
    private object? _built;

    public ListBuilder()
    {
        _items = [];
    }

    public ListBuilder(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);

        _items = new List<T>(capacity);
    }

    public ListBuilder(IEnumerable<T> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _items = new List<T>(source);
    }

    public ListBuilder(ReadOnlySpan<T> items)
    {
        _items = new List<T>(items.Length);
        _items.AddRange(items);
    }

    public int Count
    {
        get { return _items.Count; }
    }

    public bool IsReadOnly
    {
        get { return false; }
    }

    public T this[int index]
    {
        get { return _items[index]; }
        set
        {
            _items[index] = value;
            _built = null;
        }
    }

    internal static ListBuilder<T> Promote(IEnumerable<T> source)
    {
        return new ListBuilder<T>(source) { _built = source };
    }

    public ListBuilder<T> Add(T item)
    {
        _items.Add(item);
        _built = null;
        return this;
    }

    void ICollection<T>.Add(T item)
    {
        _items.Add(item);
        _built = null;
    }

    public ListBuilder<T> With(int index, T value)
    {
        _items[index] = value;
        _built = null;
        return this;
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public TCollection Build<TCollection>(Func<T[], TCollection> create)
        where TCollection : notnull
    {
        ArgumentNullException.ThrowIfNull(create);

        if (_built is TCollection built)
        {
            return built;
        }

        var result = create(_items.ToArray());
        _built = result;
        return result;
    }

    public void Clear()
    {
        _items.Clear();
        _built = null;
    }

    public bool Contains(T item)
    {
        return _items.Contains(item);
    }

    public void CopyTo(T[] array, int arrayIndex)
    {
        _items.CopyTo(array, arrayIndex);
    }

    public int IndexOf(T item)
    {
        return _items.IndexOf(item);
    }

    public void Insert(int index, T item)
    {
        _items.Insert(index, item);
        _built = null;
    }

    public bool Remove(T item)
    {
        if (!_items.Remove(item))
        {
            return false;
        }

        _built = null;
        return true;
    }

    public void RemoveAt(int index)
    {
        _items.RemoveAt(index);
        _built = null;
    }

    public IEnumerator<T> GetEnumerator()
    {
        return _items.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return _items.GetEnumerator();
    }
}

[CollectionBuilder(typeof(BuilderCollections), nameof(BuilderCollections.CreateBuildableList))]
public sealed class ListBuilder<TSource, TBuilder> : IList<TBuilder>, IReadOnlyList<TBuilder>
    where TSource : class
    where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
{
    private readonly List<BuilderSlot<TSource, TBuilder>> _items;

    // The collection this builder is known to equal, as long as every element builder in it still
    // builds the source it was promoted from: the collection it was promoted from, or the last one
    // it built. Adding, removing or replacing an element clears it.
    private object? _built;

    // The source each element builder was promoted from since _built was last known to be current.
    private Dictionary<TBuilder, TSource>? _promoted;

    public ListBuilder()
    {
        _items = [];
    }

    public ListBuilder(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);

        _items = new List<BuilderSlot<TSource, TBuilder>>(capacity);
    }

    public ListBuilder(IEnumerable<TSource> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (source is ICollection<TSource> collection)
        {
            _items = new List<BuilderSlot<TSource, TBuilder>>(collection.Count);
        }
        else if (source is IReadOnlyCollection<TSource> readOnlyCollection)
        {
            _items = new List<BuilderSlot<TSource, TBuilder>>(readOnlyCollection.Count);
        }
        else
        {
            _items = [];
        }

        foreach (var item in source)
        {
            _items.Add(item);
        }
    }

    public ListBuilder(ReadOnlySpan<TBuilder> builders)
    {
        _items = new List<BuilderSlot<TSource, TBuilder>>(builders.Length);
        foreach (var builder in builders)
        {
            _items.Add(builder);
        }
    }

    public int Count
    {
        get { return _items.Count; }
    }

    public bool IsReadOnly
    {
        get { return false; }
    }

    public TBuilder this[int index]
    {
        get { return PromoteAt(index); }
        set
        {
            _items[index] = value;
            _built = null;
        }
    }

    internal static ListBuilder<TSource, TBuilder> Promote(IEnumerable<TSource> source)
    {
        return new ListBuilder<TSource, TBuilder>(source) { _built = source };
    }

    [OverloadResolutionPriority(1)]
    public ListBuilder<TSource, TBuilder> Add(TBuilder item)
    {
        _items.Add(item);
        _built = null;
        return this;
    }

    public ListBuilder<TSource, TBuilder> Add(TSource item)
    {
        _items.Add(item);
        _built = null;
        return this;
    }

    public ListBuilder<TSource, TBuilder> Add(Action<TBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        var created = TBuilder.Create();
        _items.Add(created);
        _built = null;
        configure(created);
        return this;
    }

    void ICollection<TBuilder>.Add(TBuilder item)
    {
        _items.Add(item);
        _built = null;
    }

    [OverloadResolutionPriority(1)]
    public ListBuilder<TSource, TBuilder> With(int index, TBuilder value)
    {
        _items[index] = value;
        _built = null;
        return this;
    }

    public ListBuilder<TSource, TBuilder> With(int index, TSource value)
    {
        _items[index] = value;
        _built = null;
        return this;
    }

    public ListBuilder<TSource, TBuilder> With(int index, Action<TBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        if ((uint)index >= (uint)_items.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        var slot = _items[index];
        switch (slot)
        {
            case TBuilder builder:
                configure(builder);
                return this;
            case TSource source:
                configure(Promote(index, source));
                return this;
            case null:
                var created = TBuilder.Create();
                _items[index] = created;
                _built = null;
                configure(created);
                return this;
        }
    }

    // Builds every element builder and puts the source it built back in its place, so the element
    // builders this list handed out are detached from it once it returns. Returns the collection
    // built last time when no element changed since.
    [EditorBrowsable(EditorBrowsableState.Never)]
    public TCollection Build<TCollection>(Func<TSource[], TCollection> create)
        where TCollection : notnull
    {
        ArgumentNullException.ThrowIfNull(create);

        for (var i = 0; i < _items.Count; i++)
        {
            if (_items[i] is not TBuilder builder)
            {
                continue;
            }

            var element = builder.Build();
            _items[i] = element;

            if (
                _built is not null
                && !(
                    _promoted is not null
                    && _promoted.TryGetValue(builder, out var original)
                    && ReferenceEquals(original, element)
                )
            )
            {
                _built = null;
            }
        }

        _promoted?.Clear();

        if (_built is TCollection built)
        {
            return built;
        }

        var elements = new TSource[_items.Count];
        for (var i = 0; i < elements.Length; i++)
        {
            elements[i] = _items[i] is TSource source ? source : null!;
        }

        var result = create(elements);
        _built = result;
        return result;
    }

    public void Clear()
    {
        _items.Clear();
        _built = null;
    }

    public bool Contains(TBuilder? item)
    {
        return IndexOf(item) >= 0;
    }

    public void CopyTo(TBuilder[] array, int arrayIndex)
    {
        ArgumentNullException.ThrowIfNull(array);
        ArgumentOutOfRangeException.ThrowIfNegative(arrayIndex);

        if (array.Length - arrayIndex < _items.Count)
        {
            throw new ArgumentException("Destination array is not long enough.");
        }

        for (var i = 0; i < _items.Count; i++)
        {
            array[arrayIndex + i] = PromoteAt(i);
        }
    }

    public int IndexOf(TBuilder? item)
    {
        for (var i = 0; i < _items.Count; i++)
        {
            switch (_items[i])
            {
                case TBuilder existing
                    when EqualityComparer<TBuilder>.Default.Equals(existing, item):
                case null when item is null:
                    return i;
            }
        }

        return -1;
    }

    public void Insert(int index, TBuilder item)
    {
        _items.Insert(index, item);
        _built = null;
    }

    public bool Remove(TBuilder? item)
    {
        var index = IndexOf(item);
        if (index < 0)
        {
            return false;
        }

        _items.RemoveAt(index);
        _built = null;
        return true;
    }

    public void RemoveAt(int index)
    {
        _items.RemoveAt(index);
        _built = null;
    }

    public IEnumerator<TBuilder> GetEnumerator()
    {
        for (var i = 0; i < _items.Count; i++)
        {
            yield return PromoteAt(i);
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    private TBuilder PromoteAt(int index)
    {
        var slot = _items[index];
        switch (slot)
        {
            case TBuilder builder:
                return builder;
            case TSource source:
                return Promote(index, source);
            case null:
                return null!;
        }
    }

    private TBuilder Promote(int index, TSource source)
    {
        var promoted = TBuilder.Create(source);
        _items[index] = promoted;

        if (_built is not null)
        {
            _promoted ??= new Dictionary<TBuilder, TSource>(ReferenceEqualityComparer.Instance);
            _promoted.Add(promoted, source);
        }

        return promoted;
    }
}
