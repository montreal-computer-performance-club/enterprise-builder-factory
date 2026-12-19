using System.Collections.Immutable;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

/// <summary>
/// A property whose slot holds a list or a dictionary.
/// </summary>
internal sealed class CollectionSlotBuilderPropertySpec : SlotBackedBuilderPropertySpec
{
    public required CollectionKind CollectionKind { get; init; }

    // The type arguments of the builder the slot holds.
    public required ImmutableArray<string> SlotBuilderTypeArguments { get; init; }

    // Whether a With method takes the collection as the model declares it.
    public required bool EmitSourceWithOverload { get; init; }
    public ImmutableArrayKind ImmutableArrayKind { get; init; } = ImmutableArrayKind.None;

    // The function that makes the builder from the model's collection. It takes the type
    // arguments of the builder, and the comparer of a dictionary that has one.
    public required string PromoteFunction { get; init; }
    public string PromoteComparerProperty { get; init; } = String.Empty;

    // What creates the collection from its built elements: see SelectListFactory.
    public string FactoryCallee { get; init; } = String.Empty;
    public string FactoryWrapperCallee { get; init; } = String.Empty;
    public required FactoryArguments FactoryArguments { get; init; }
    public required ImmutableArray<string> FactoryTypeArguments { get; init; }

    public override bool Equals(BuilderPropertySpec? other)
    {
        return base.Equals(other)
            && other is CollectionSlotBuilderPropertySpec collection
            && CollectionKind == collection.CollectionKind
            && EmitSourceWithOverload == collection.EmitSourceWithOverload
            && ImmutableArrayKind == collection.ImmutableArrayKind
            && FactoryArguments == collection.FactoryArguments
            && SlotBuilderTypeArguments.SequenceEqual(
                collection.SlotBuilderTypeArguments,
                StringComparer.Ordinal
            )
            && String.Equals(PromoteFunction, collection.PromoteFunction, StringComparison.Ordinal)
            && String.Equals(
                PromoteComparerProperty,
                collection.PromoteComparerProperty,
                StringComparison.Ordinal
            )
            && String.Equals(FactoryCallee, collection.FactoryCallee, StringComparison.Ordinal)
            && String.Equals(
                FactoryWrapperCallee,
                collection.FactoryWrapperCallee,
                StringComparison.Ordinal
            )
            && FactoryTypeArguments.SequenceEqual(
                collection.FactoryTypeArguments,
                StringComparer.Ordinal
            );
    }

    public override int GetHashCode()
    {
        var hashCode = new HashCode();
        hashCode.Add(base.GetHashCode());
        hashCode.Add((int)CollectionKind);
        foreach (var typeArgument in SlotBuilderTypeArguments)
        {
            hashCode.Add(typeArgument, StringComparer.Ordinal);
        }

        hashCode.Add(EmitSourceWithOverload);
        hashCode.Add((int)ImmutableArrayKind);
        hashCode.Add(PromoteFunction, StringComparer.Ordinal);
        hashCode.Add(PromoteComparerProperty, StringComparer.Ordinal);
        hashCode.Add(FactoryCallee, StringComparer.Ordinal);
        hashCode.Add(FactoryWrapperCallee, StringComparer.Ordinal);
        hashCode.Add((int)FactoryArguments);
        foreach (var typeArgument in FactoryTypeArguments)
        {
            hashCode.Add(typeArgument, StringComparer.Ordinal);
        }

        return hashCode.ToHashCode();
    }
}
