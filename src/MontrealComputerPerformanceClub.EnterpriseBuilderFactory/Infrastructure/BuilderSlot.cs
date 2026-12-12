using System.ComponentModel;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure;

[EditorBrowsable(EditorBrowsableState.Never)]
public union BuilderSlot<TSource, TBuilder>(TSource?, TBuilder?)
    where TSource : class
    where TBuilder : class;

[EditorBrowsable(EditorBrowsableState.Never)]
public static class BuilderSlot
{
    public static TBuilder? GetOrPromote<TSource, TBuilder>(ref BuilderSlot<TSource, TBuilder> slot)
        where TSource : class
        where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
    {
        switch (slot)
        {
            case TBuilder builder:
                return builder;
            case TSource source:
                var promoted = TBuilder.Create(source);
                slot = promoted;
                return promoted;
            case null:
                return null;
        }
    }

    public static TBuilder? GetOrPromote<TSource, TBuilder>(
        ref BuilderSlot<TSource, TBuilder> slot,
        Func<TSource, TBuilder> promote
    )
        where TSource : class
        where TBuilder : class
    {
        ArgumentNullException.ThrowIfNull(promote);

        switch (slot)
        {
            case TBuilder builder:
                return builder;
            case TSource source:
                var promoted = promote(source);
                slot = promoted;
                return promoted;
            case null:
                return null;
        }
    }

    public static TBuilder GetOrInitialize<TSource, TBuilder>(
        ref BuilderSlot<TSource, TBuilder> slot
    )
        where TSource : class
        where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
    {
        switch (slot)
        {
            case TBuilder builder:
                return builder;
            case TSource source:
                var promoted = TBuilder.Create(source);
                slot = promoted;
                return promoted;
            case null:
                var created = TBuilder.Create();
                slot = created;
                return created;
        }
    }

    public static TBuilder GetOrInitialize<TSource, TBuilder>(
        ref BuilderSlot<TSource, TBuilder> slot,
        Func<TBuilder> create,
        Func<TSource, TBuilder> promote
    )
        where TSource : class
        where TBuilder : class
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(promote);

        switch (slot)
        {
            case TBuilder builder:
                return builder;
            case TSource source:
                var promoted = promote(source);
                slot = promoted;
                return promoted;
            case null:
                var created = create();
                slot = created;
                return created;
        }
    }

    public static TSource? Build<TSource, TBuilder>(BuilderSlot<TSource, TBuilder> slot)
        where TSource : class
        where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
    {
        switch (slot)
        {
            case TBuilder builder:
                return builder.Build();
            case TSource source:
                return source;
            case null:
                return null;
        }
    }

    // The overloads below build a collection slot: create turns the built elements, a fresh array
    // it may keep, into the collection type the model declares. BuildOrEmpty is for a collection
    // the model declares non-nullable.

    public static TCollection? Build<TCollection, T>(
        BuilderSlot<TCollection, ListBuilder<T>> slot,
        Func<T[], TCollection> create
    )
        where TCollection : class
    {
        ArgumentNullException.ThrowIfNull(create);

        switch (slot)
        {
            case ListBuilder<T> builder:
                return builder.Build(create);
            case TCollection source:
                return source;
            case null:
                return null;
        }
    }

    public static TCollection BuildOrEmpty<TCollection, T>(
        BuilderSlot<TCollection, ListBuilder<T>> slot,
        Func<T[], TCollection> create
    )
        where TCollection : class
    {
        return Build(slot, create) ?? create([]);
    }

    public static TCollection? Build<TCollection, TSource, TBuilder>(
        BuilderSlot<TCollection, ListBuilder<TSource, TBuilder>> slot,
        Func<TSource[], TCollection> create
    )
        where TCollection : class
        where TSource : class
        where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
    {
        ArgumentNullException.ThrowIfNull(create);

        switch (slot)
        {
            case ListBuilder<TSource, TBuilder> builder:
                return builder.Build(create);
            case TCollection source:
                return source;
            case null:
                return null;
        }
    }

    public static TCollection BuildOrEmpty<TCollection, TSource, TBuilder>(
        BuilderSlot<TCollection, ListBuilder<TSource, TBuilder>> slot,
        Func<TSource[], TCollection> create
    )
        where TCollection : class
        where TSource : class
        where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
    {
        return Build(slot, create) ?? create([]);
    }

    public static TCollection? Build<TCollection, TKey, TValue>(
        BuilderSlot<TCollection, DictionaryBuilder<TKey, TValue>> slot,
        Func<KeyValuePair<TKey, TValue>[], IEqualityComparer<TKey>, TCollection> create
    )
        where TCollection : class
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(create);

        switch (slot)
        {
            case DictionaryBuilder<TKey, TValue> builder:
                return builder.Build(create);
            case TCollection source:
                return source;
            case null:
                return null;
        }
    }

    public static TCollection BuildOrEmpty<TCollection, TKey, TValue>(
        BuilderSlot<TCollection, DictionaryBuilder<TKey, TValue>> slot,
        Func<KeyValuePair<TKey, TValue>[], IEqualityComparer<TKey>, TCollection> create
    )
        where TCollection : class
        where TKey : notnull
    {
        return Build(slot, create) ?? create([], EqualityComparer<TKey>.Default);
    }

    public static TCollection? Build<TCollection, TKey, TSource, TBuilder>(
        BuilderSlot<TCollection, DictionaryBuilder<TKey, TSource, TBuilder>> slot,
        Func<KeyValuePair<TKey, TSource>[], IEqualityComparer<TKey>, TCollection> create
    )
        where TCollection : class
        where TKey : notnull
        where TSource : class
        where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
    {
        ArgumentNullException.ThrowIfNull(create);

        switch (slot)
        {
            case DictionaryBuilder<TKey, TSource, TBuilder> builder:
                return builder.Build(create);
            case TCollection source:
                return source;
            case null:
                return null;
        }
    }

    public static TCollection BuildOrEmpty<TCollection, TKey, TSource, TBuilder>(
        BuilderSlot<TCollection, DictionaryBuilder<TKey, TSource, TBuilder>> slot,
        Func<KeyValuePair<TKey, TSource>[], IEqualityComparer<TKey>, TCollection> create
    )
        where TCollection : class
        where TKey : notnull
        where TSource : class
        where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
    {
        return Build(slot, create) ?? create([], EqualityComparer<TKey>.Default);
    }
}
