using System.Collections.Immutable;
using System.ComponentModel;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure;

[EditorBrowsable(EditorBrowsableState.Never)]
public static class BuilderCollections
{
    public static ListBuilder<T> CreateList<T>(ReadOnlySpan<T> items)
    {
        return new ListBuilder<T>(items);
    }

    public static ListBuilder<TSource, TBuilder> CreateBuildableList<TSource, TBuilder>(
        ReadOnlySpan<TBuilder> items
    )
        where TSource : class
        where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
    {
        return new ListBuilder<TSource, TBuilder>(items);
    }

    // The Promote* factories copy a collection that belongs to an immutable model and remember it,
    // so that building the promoted builder without having changed it returns that same collection.

    public static ListBuilder<T> PromoteList<T>(IEnumerable<T> source)
    {
        return ListBuilder<T>.Promote(source);
    }

    public static ListBuilder<TSource, TBuilder> PromoteBuildableList<TSource, TBuilder>(
        IEnumerable<TSource> source
    )
        where TSource : class
        where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
    {
        return ListBuilder<TSource, TBuilder>.Promote(source);
    }

    public static DictionaryBuilder<TKey, TValue> PromoteDictionary<TKey, TValue>(
        IEnumerable<KeyValuePair<TKey, TValue>> source,
        IEqualityComparer<TKey>? comparer = null
    )
        where TKey : notnull
    {
        return DictionaryBuilder<TKey, TValue>.Promote(source, comparer);
    }

    public static DictionaryBuilder<TKey, TSource, TBuilder> PromoteBuildableDictionary<
        TKey,
        TSource,
        TBuilder
    >(IEnumerable<KeyValuePair<TKey, TSource>> source, IEqualityComparer<TKey>? comparer = null)
        where TKey : notnull
        where TSource : class
        where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
    {
        return DictionaryBuilder<TKey, TSource, TBuilder>.Promote(source, comparer);
    }

    public static ImmutableArray<T> ToImmutableArray<T>(IReadOnlyList<T>? items)
    {
        return items switch
        {
            null => default,
            ImmutableArray<T> array => array,
            _ => [.. items],
        };
    }

    public static ImmutableArray<T>? ToNullableImmutableArray<T>(IReadOnlyList<T>? items)
    {
        return items is null ? null : ToImmutableArray(items);
    }
}
