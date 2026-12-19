using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

internal sealed partial class BuilderSpec : IEquatable<BuilderSpec>
{
    public required string Namespace { get; init; }
    public required ImmutableArray<string> TypeHierarchy { get; init; }
    public required Identifier BuilderConstructorIdentifier { get; init; }
    public required string OuterModelTypeName { get; init; }

    // The name of the model alone, as messages give it.
    public required string OuterModelName { get; init; }
    public required string BuilderFullTypeName { get; init; }
    public required bool EmitParameterlessConstructor { get; init; }
    public required bool EmitCopyConstructor { get; init; }
    public required bool EmitEnterpriseBuilderInterface { get; init; }
    public required bool EmitBuildMethod { get; init; }

    // The field that holds the model the builder is known to equal, when it emits Build.
    public required Identifier SnapshotFieldIdentifier { get; init; }

    public required ImmutableArray<BuilderPropertySpec> Properties { get; init; }

    public required string HintName { get; init; }

    public static bool IsCandidateSyntax(SyntaxNode node)
    {
        if (
            node is not ClassDeclarationSyntax targetClass
            || !targetClass.Modifiers.Any(SyntaxKind.PartialKeyword)
        )
        {
            return false;
        }

        if (targetClass.Parent is not ClassDeclarationSyntax)
        {
            return false;
        }

        for (var current = targetClass.Parent; current is not null; current = current.Parent)
        {
            if (current is BaseNamespaceDeclarationSyntax or CompilationUnitSyntax)
            {
                return true;
            }

            if (
                current is not ClassDeclarationSyntax enclosingClass
                || !enclosingClass.Modifiers.Any(SyntaxKind.PartialKeyword)
            )
            {
                return false;
            }
        }

        return false;
    }

    public bool Equals(BuilderSpec? other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return String.Equals(Namespace, other.Namespace, StringComparison.Ordinal)
            && TypeHierarchy.SequenceEqual(other.TypeHierarchy, StringComparer.Ordinal)
            && BuilderConstructorIdentifier == other.BuilderConstructorIdentifier
            && String.Equals(OuterModelTypeName, other.OuterModelTypeName, StringComparison.Ordinal)
            && String.Equals(OuterModelName, other.OuterModelName, StringComparison.Ordinal)
            && String.Equals(
                BuilderFullTypeName,
                other.BuilderFullTypeName,
                StringComparison.Ordinal
            )
            && EmitParameterlessConstructor == other.EmitParameterlessConstructor
            && EmitCopyConstructor == other.EmitCopyConstructor
            && EmitEnterpriseBuilderInterface == other.EmitEnterpriseBuilderInterface
            && EmitBuildMethod == other.EmitBuildMethod
            && SnapshotFieldIdentifier == other.SnapshotFieldIdentifier
            && Properties.SequenceEqual(other.Properties)
            && String.Equals(HintName, other.HintName, StringComparison.Ordinal);
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as BuilderSpec);
    }

    public override int GetHashCode()
    {
        var hashCode = new HashCode();
        hashCode.Add(Namespace, StringComparer.Ordinal);
        foreach (var typeHeader in TypeHierarchy)
        {
            hashCode.Add(typeHeader, StringComparer.Ordinal);
        }
        hashCode.Add(BuilderConstructorIdentifier);
        hashCode.Add(OuterModelTypeName, StringComparer.Ordinal);
        hashCode.Add(OuterModelName, StringComparer.Ordinal);
        hashCode.Add(BuilderFullTypeName, StringComparer.Ordinal);
        hashCode.Add(EmitParameterlessConstructor);
        hashCode.Add(EmitCopyConstructor);
        hashCode.Add(EmitEnterpriseBuilderInterface);
        hashCode.Add(EmitBuildMethod);
        hashCode.Add(SnapshotFieldIdentifier);
        foreach (var property in Properties)
        {
            hashCode.Add(property);
        }
        hashCode.Add(HintName, StringComparer.Ordinal);
        return hashCode.ToHashCode();
    }
}
