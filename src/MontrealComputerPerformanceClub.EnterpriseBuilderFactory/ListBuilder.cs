using System.Collections;
using System.Runtime.CompilerServices;
using MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

[CollectionBuilder(typeof(BuilderCollections), nameof(BuilderCollections.CreateList))]
public sealed class ListBuilder<T> : IList<T>, IReadOnlyList<T>
{
    private readonly List<T> _items;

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
        set { _items[index] = value; }
    }

    public ListBuilder<T> Add(T item)
    {
        _items.Add(item);
        return this;
    }

    void ICollection<T>.Add(T item)
    {
        _items.Add(item);
    }

    public ListBuilder<T> With(int index, T value)
    {
        _items[index] = value;
        return this;
    }

    public void Clear()
    {
        _items.Clear();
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
    }

    public bool Remove(T item)
    {
        return _items.Remove(item);
    }

    public void RemoveAt(int index)
    {
        _items.RemoveAt(index);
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
        set { _items[index] = value; }
    }

    [OverloadResolutionPriority(1)]
    public ListBuilder<TSource, TBuilder> Add(TBuilder item)
    {
        _items.Add(item);
        return this;
    }

    public ListBuilder<TSource, TBuilder> Add(TSource item)
    {
        _items.Add(item);
        return this;
    }

    public ListBuilder<TSource, TBuilder> Add(Action<TBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        var created = TBuilder.Create();
        _items.Add(created);
        configure(created);
        return this;
    }

    void ICollection<TBuilder>.Add(TBuilder item)
    {
        _items.Add(item);
    }

    [OverloadResolutionPriority(1)]
    public ListBuilder<TSource, TBuilder> With(int index, TBuilder value)
    {
        _items[index] = value;
        return this;
    }

    public ListBuilder<TSource, TBuilder> With(int index, TSource value)
    {
        _items[index] = value;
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
                var promoted = TBuilder.Create(source);
                _items[index] = promoted;
                configure(promoted);
                return this;
            case null:
                var created = TBuilder.Create();
                _items[index] = created;
                configure(created);
                return this;
        }
    }

    public void Clear()
    {
        _items.Clear();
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
    }

    public bool Remove(TBuilder? item)
    {
        var index = IndexOf(item);
        if (index < 0)
        {
            return false;
        }

        _items.RemoveAt(index);
        return true;
    }

    public void RemoveAt(int index)
    {
        _items.RemoveAt(index);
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
                var promoted = TBuilder.Create(source);
                _items[index] = promoted;
                return promoted;
            case null:
                return null!;
        }
    }
}
