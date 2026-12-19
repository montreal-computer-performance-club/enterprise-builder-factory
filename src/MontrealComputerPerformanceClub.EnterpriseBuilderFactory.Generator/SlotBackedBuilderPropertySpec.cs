namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

/// <summary>
/// A property the builder holds in a slot: a model that has a builder of its own, or a collection.
/// </summary>
internal abstract class SlotBackedBuilderPropertySpec : BuilderPropertySpec
{
    public required string SlotSourceTypeName { get; init; }

    // The builder a slot holds: its whole name for a model, and for a collection its name
    // without the type arguments.
    public required string SlotBuilderTypeName { get; init; }
    public required string SourceInputParameterTypeName { get; init; }
    public required Identifier BackingFieldIdentifier { get; init; }

    // The local of the generated Build method that holds what the slot built.
    public required Identifier BuildLocalIdentifier { get; init; }

    public override bool Equals(BuilderPropertySpec? other)
    {
        return base.Equals(other)
            && other is SlotBackedBuilderPropertySpec slotBacked
            && String.Equals(
                SlotSourceTypeName,
                slotBacked.SlotSourceTypeName,
                StringComparison.Ordinal
            )
            && String.Equals(
                SlotBuilderTypeName,
                slotBacked.SlotBuilderTypeName,
                StringComparison.Ordinal
            )
            && String.Equals(
                SourceInputParameterTypeName,
                slotBacked.SourceInputParameterTypeName,
                StringComparison.Ordinal
            )
            && BackingFieldIdentifier == slotBacked.BackingFieldIdentifier
            && BuildLocalIdentifier == slotBacked.BuildLocalIdentifier;
    }

    public override int GetHashCode()
    {
        var hashCode = new HashCode();
        hashCode.Add(base.GetHashCode());
        hashCode.Add(SlotSourceTypeName, StringComparer.Ordinal);
        hashCode.Add(SlotBuilderTypeName, StringComparer.Ordinal);
        hashCode.Add(SourceInputParameterTypeName, StringComparer.Ordinal);
        hashCode.Add(BackingFieldIdentifier);
        hashCode.Add(BuildLocalIdentifier);
        return hashCode.ToHashCode();
    }
}
