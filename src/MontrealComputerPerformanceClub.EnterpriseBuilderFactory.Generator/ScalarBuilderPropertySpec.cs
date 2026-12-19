namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

/// <summary>
/// A property whose value the builder holds itself.
/// </summary>
internal sealed class ScalarBuilderPropertySpec : BuilderPropertySpec
{
    // The type of the builder's property.
    public required string TypeName { get; init; }
    public required ChangeCheck SetterChangeCheck { get; init; }

    public override bool Equals(BuilderPropertySpec? other)
    {
        return base.Equals(other)
            && other is ScalarBuilderPropertySpec scalar
            && SetterChangeCheck == scalar.SetterChangeCheck
            && String.Equals(TypeName, scalar.TypeName, StringComparison.Ordinal);
    }

    public override int GetHashCode()
    {
        var hashCode = new HashCode();
        hashCode.Add(base.GetHashCode());
        hashCode.Add(TypeName, StringComparer.Ordinal);
        hashCode.Add((int)SetterChangeCheck);
        return hashCode.ToHashCode();
    }
}
