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
}
