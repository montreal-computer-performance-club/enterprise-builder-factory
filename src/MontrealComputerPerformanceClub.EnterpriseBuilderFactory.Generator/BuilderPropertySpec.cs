namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

/// <summary>
/// What the builder gets for a property of the model: either the value itself, or a slot.
/// </summary>
internal closed partial class BuilderPropertySpec : IEquatable<BuilderPropertySpec>
{
    public required string AccessibilityKeyword { get; init; }
    public required Identifier PropertyIdentifier { get; init; }
    public required Identifier WithMethodIdentifier { get; init; }
    public required Identifier ParameterIdentifier { get; init; }
    public required NullHandling BuildNullHandling { get; init; }

    public virtual bool Equals(BuilderPropertySpec? other)
    {
        return other is not null
            && GetType() == other.GetType()
            && BuildNullHandling == other.BuildNullHandling
            && String.Equals(
                AccessibilityKeyword,
                other.AccessibilityKeyword,
                StringComparison.Ordinal
            )
            && PropertyIdentifier == other.PropertyIdentifier
            && WithMethodIdentifier == other.WithMethodIdentifier
            && ParameterIdentifier == other.ParameterIdentifier;
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as BuilderPropertySpec);
    }

    public override int GetHashCode()
    {
        var hashCode = new HashCode();
        hashCode.Add(AccessibilityKeyword, StringComparer.Ordinal);
        hashCode.Add(PropertyIdentifier);
        hashCode.Add(WithMethodIdentifier);
        hashCode.Add(ParameterIdentifier);
        hashCode.Add((int)BuildNullHandling);
        return hashCode.ToHashCode();
    }
}
