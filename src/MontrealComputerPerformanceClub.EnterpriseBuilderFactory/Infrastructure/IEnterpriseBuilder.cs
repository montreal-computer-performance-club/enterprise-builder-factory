using System.ComponentModel;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure;

[EditorBrowsable(EditorBrowsableState.Never)]
public interface IEnterpriseBuilder<TSource, TBuilder>
    where TSource : class
    where TBuilder : class, IEnterpriseBuilder<TSource, TBuilder>
{
    static abstract TBuilder Create();

    static abstract TBuilder Create(TSource source);

    TSource Build();
}
