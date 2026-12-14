using Microsoft.CodeAnalysis;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

internal readonly struct CollectionTypeInfo
{
    public required string TypeNamespace { get; init; }
    public required string TypeName { get; init; }
    public required CollectionKind Kind { get; init; }

    // The key type of a dictionary.
    public ITypeSymbol? KeyType { get; init; }
    public required ITypeSymbol ElementOrValueType { get; init; }
    public ImmutableArrayKind ImmutableArrayKind { get; init; }
    public string? DictionaryComparerPropertyName { get; init; }
}
