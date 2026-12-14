using System.Collections.Immutable;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

internal sealed partial class BuilderPropertySpec : IEquatable<BuilderPropertySpec>
{
    public required SlotKind SlotKind { get; init; }
    public required string AccessibilityKeyword { get; init; }

    // The type of the builder's property, for a scalar.
    public string TypeName { get; init; } = String.Empty;
    public required Identifier PropertyIdentifier { get; init; }
    public required Identifier WithMethodIdentifier { get; init; }
    public required Identifier ParameterIdentifier { get; init; }
    public string SlotSourceTypeName { get; init; } = String.Empty;

    // The builder a slot holds: its whole name for a model, and for a collection its name
    // without the type arguments, which follow.
    public string SlotBuilderTypeName { get; init; } = String.Empty;
    public ImmutableArray<string> SlotBuilderTypeArguments { get; init; } = [];
    public string SourceInputParameterTypeName { get; init; } = String.Empty;
    public bool EmitSourceWithOverload { get; init; }
    public ImmutableArrayKind ImmutableArrayKind { get; init; } = ImmutableArrayKind.None;

    // For a collection, the function that makes its builder from the model's collection. It
    // takes the type arguments of the builder, and the comparer of a dictionary that has one.
    public string PromoteFunction { get; init; } = String.Empty;
    public string PromoteComparerProperty { get; init; } = String.Empty;

    // For a collection, what creates it from its built elements: see SelectListFactory.
    public string FactoryCallee { get; init; } = String.Empty;
    public string FactoryWrapperCallee { get; init; } = String.Empty;
    public FactoryArguments FactoryArguments { get; init; } = FactoryArguments.Items;
    public ImmutableArray<string> FactoryTypeArguments { get; init; } = [];
    public Identifier? BackingFieldIdentifier { get; init; }

    // The local of the generated Build method that holds what the slot built.
    public Identifier? BuildLocalIdentifier { get; init; }
    public required NullHandling BuildNullHandling { get; init; }

    // The message, as a string literal, of the exception for a required property left null.
    public string BuildRequiredMessage { get; init; } = String.Empty;
    public ChangeCheck SetterChangeCheck { get; init; } = ChangeCheck.Always;

    public bool IsSlotBacked
    {
        get { return SlotKind != SlotKind.Scalar; }
    }

    public bool Equals(BuilderPropertySpec other)
    {
        return SlotKind == other.SlotKind
            && EmitSourceWithOverload == other.EmitSourceWithOverload
            && ImmutableArrayKind == other.ImmutableArrayKind
            && FactoryArguments == other.FactoryArguments
            && BuildNullHandling == other.BuildNullHandling
            && SetterChangeCheck == other.SetterChangeCheck
            && String.Equals(
                AccessibilityKeyword,
                other.AccessibilityKeyword,
                StringComparison.Ordinal
            )
            && String.Equals(TypeName, other.TypeName, StringComparison.Ordinal)
            && PropertyIdentifier == other.PropertyIdentifier
            && WithMethodIdentifier == other.WithMethodIdentifier
            && ParameterIdentifier == other.ParameterIdentifier
            && String.Equals(SlotSourceTypeName, other.SlotSourceTypeName, StringComparison.Ordinal)
            && String.Equals(
                SlotBuilderTypeName,
                other.SlotBuilderTypeName,
                StringComparison.Ordinal
            )
            && SlotBuilderTypeArguments.SequenceEqual(
                other.SlotBuilderTypeArguments,
                StringComparer.Ordinal
            )
            && String.Equals(
                SourceInputParameterTypeName,
                other.SourceInputParameterTypeName,
                StringComparison.Ordinal
            )
            && String.Equals(PromoteFunction, other.PromoteFunction, StringComparison.Ordinal)
            && String.Equals(
                PromoteComparerProperty,
                other.PromoteComparerProperty,
                StringComparison.Ordinal
            )
            && String.Equals(FactoryCallee, other.FactoryCallee, StringComparison.Ordinal)
            && String.Equals(
                FactoryWrapperCallee,
                other.FactoryWrapperCallee,
                StringComparison.Ordinal
            )
            && FactoryTypeArguments.SequenceEqual(
                other.FactoryTypeArguments,
                StringComparer.Ordinal
            )
            && BackingFieldIdentifier == other.BackingFieldIdentifier
            && BuildLocalIdentifier == other.BuildLocalIdentifier
            && String.Equals(
                BuildRequiredMessage,
                other.BuildRequiredMessage,
                StringComparison.Ordinal
            );
    }

    public override bool Equals(object? obj)
    {
        return obj is BuilderPropertySpec other && Equals(other);
    }

    public override int GetHashCode()
    {
        var hashCode = new HashCode();
        hashCode.Add((int)SlotKind);
        hashCode.Add(AccessibilityKeyword, StringComparer.Ordinal);
        hashCode.Add(TypeName, StringComparer.Ordinal);
        hashCode.Add(PropertyIdentifier);
        hashCode.Add(WithMethodIdentifier);
        hashCode.Add(ParameterIdentifier);
        hashCode.Add(SlotSourceTypeName, StringComparer.Ordinal);
        hashCode.Add(SlotBuilderTypeName, StringComparer.Ordinal);
        foreach (var typeArgument in SlotBuilderTypeArguments)
        {
            hashCode.Add(typeArgument, StringComparer.Ordinal);
        }

        hashCode.Add(SourceInputParameterTypeName, StringComparer.Ordinal);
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

        hashCode.Add(BackingFieldIdentifier);
        hashCode.Add(BuildLocalIdentifier);
        hashCode.Add((int)BuildNullHandling);
        hashCode.Add(BuildRequiredMessage, StringComparer.Ordinal);
        hashCode.Add((int)SetterChangeCheck);
        return hashCode.ToHashCode();
    }
}
