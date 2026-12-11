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
}
