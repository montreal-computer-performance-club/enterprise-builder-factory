using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

partial class BuilderSpec
{
    public sealed class Builder(GeneratorAttributeSyntaxContext context)
    {
        public bool TryBuild(CancellationToken ct, [MaybeNullWhen(false)] out BuilderSpec spec)
        {
            if (context.TargetSymbol is not INamedTypeSymbol targetTypeSymbol)
            {
                spec = null;
                return false;
            }

            if (targetTypeSymbol.ContainingType is not { } outerModelSymbol)
            {
                spec = null;
                return false;
            }

            var hierarchy = ImmutableArray.CreateBuilder<string>();
            var hintParts = ImmutableArray.CreateBuilder<string>();

            for (
                var current = targetTypeSymbol;
                current is not null;
                current = current.ContainingType
            )
            {
                ct.ThrowIfCancellationRequested();

                if (
                    current.TypeKind != TypeKind.Class
                    || !Symbols.AllDeclarationsArePartialClasses(current, ct)
                )
                {
                    spec = null;
                    return false;
                }

                hierarchy.Add(FormatClassHeader(current));
                hintParts.Add(current.Arity > 0 ? $"{current.Name}_{current.Arity}" : current.Name);
            }

            hierarchy.Reverse();
            hintParts.Reverse();

            var compilation = context.SemanticModel.Compilation;
            var properties = ExtractGetInitProperties(
                outerModelSymbol,
                targetTypeSymbol,
                compilation,
                ct,
                out var snapshotFieldIdentifier
            );
            var buildSupport = BuildSupport.Resolve(
                targetTypeSymbol,
                outerModelSymbol,
                compilation
            );

            var builderConstructorName = new Identifier(targetTypeSymbol.Name);
            var outerModelTypeName = outerModelSymbol
                .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                .ToDisplayString(Constants.TypeDisplayFormat);
            var builderFullTypeName = targetTypeSymbol
                .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                .ToDisplayString(Constants.TypeDisplayFormat);

            var explicitParameterlessCtor = targetTypeSymbol.InstanceConstructors.FirstOrDefault(
                static c => !c.IsImplicitlyDeclared && c.Parameters.IsEmpty
            );
            var explicitCopyCtor = targetTypeSymbol.InstanceConstructors.FirstOrDefault(c =>
                !c.IsImplicitlyDeclared
                && c.Parameters.Length == 1
                && SymbolEqualityComparer.Default.Equals(c.Parameters[0].Type, outerModelSymbol)
            );

            var emitCopyConstructor = !outerModelSymbol.IsStatic && explicitCopyCtor is null;
            var emitParameterlessConstructor =
                emitCopyConstructor && explicitParameterlessCtor is null;
            var emitEnterpriseBuilderInterface =
                buildSupport != BuildSupport.None
                && (
                    emitParameterlessConstructor
                    || (
                        explicitParameterlessCtor is not null
                        && explicitParameterlessCtor.DeclaredAccessibility != Accessibility.Private
                    )
                )
                && (
                    emitCopyConstructor
                    || (
                        explicitCopyCtor is not null
                        && explicitCopyCtor.DeclaredAccessibility != Accessibility.Private
                    )
                );

            var ns = targetTypeSymbol.ContainingNamespace.IsGlobalNamespace
                ? String.Empty
                : targetTypeSymbol.ContainingNamespace.ToDisplayString();

            var hintPrefix = String.IsNullOrEmpty(ns) ? String.Empty : $"{ns}.";
            var hintName = $"{hintPrefix}{String.Join(".", hintParts)}.g.cs";

            spec = new BuilderSpec
            {
                Namespace = ns,
                TypeHierarchy = hierarchy.ToImmutable(),
                BuilderConstructorIdentifier = builderConstructorName,
                OuterModelTypeName = outerModelTypeName,
                OuterModelName = outerModelSymbol.Name,
                BuilderFullTypeName = builderFullTypeName,
                EmitParameterlessConstructor = emitParameterlessConstructor,
                EmitCopyConstructor = emitCopyConstructor,
                EmitEnterpriseBuilderInterface = emitEnterpriseBuilderInterface,
                EmitBuildMethod = buildSupport == BuildSupport.Generated,
                SnapshotFieldIdentifier = snapshotFieldIdentifier,
                Properties = properties,
                HintName = hintName,
            };
            return true;
        }

        private static ImmutableArray<BuilderPropertySpec> ExtractGetInitProperties(
            INamedTypeSymbol outerModelSymbol,
            INamedTypeSymbol builderSymbol,
            Compilation compilation,
            CancellationToken cancellationToken,
            out Identifier snapshotFieldIdentifier
        )
        {
            var inheritanceChain = new List<INamedTypeSymbol>();
            for (
                var current = outerModelSymbol;
                current is not null && current.SpecialType != SpecialType.System_Object;
                current = current.BaseType
            )
            {
                inheritanceChain.Add(current);
            }

            inheritanceChain.Reverse();

            var fieldNames = new FieldNameSet();

            foreach (var existingMember in builderSymbol.GetMembers())
            {
                if (!existingMember.IsImplicitlyDeclared)
                {
                    fieldNames.Forbid(existingMember.Name);
                }
            }

            var orderedSpecs = new List<BuilderPropertySpec?>();
            var indexByName = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (var type in inheritanceChain)
            {
                cancellationToken.ThrowIfCancellationRequested();

                foreach (var member in type.GetMembers())
                {
                    if (member is not IPropertySymbol property)
                    {
                        if (
                            !member.IsImplicitlyDeclared
                            && indexByName.TryGetValue(member.Name, out var hiddenByNonPropIndex)
                        )
                        {
                            orderedSpecs[hiddenByNonPropIndex] = null;
                            indexByName.Remove(member.Name);
                        }

                        continue;
                    }

                    var builder = new BuilderPropertySpec.Builder(
                        property,
                        builderSymbol,
                        fieldNames,
                        compilation
                    );
                    if (!builder.TryBuild(cancellationToken, out var propertySpec))
                    {
                        if (
                            !property.IsOverride
                            && indexByName.TryGetValue(property.Name, out var shadowedIndex)
                        )
                        {
                            orderedSpecs[shadowedIndex] = null;
                            indexByName.Remove(property.Name);
                        }

                        continue;
                    }

                    if (indexByName.TryGetValue(property.Name, out var existingIndex))
                    {
                        orderedSpecs[existingIndex] = propertySpec;
                    }
                    else
                    {
                        indexByName[property.Name] = orderedSpecs.Count;
                        orderedSpecs.Add(propertySpec);
                    }
                }
            }

            snapshotFieldIdentifier = fieldNames.Allocate("snapshot");
            return [.. orderedSpecs.OfType<BuilderPropertySpec>()];
        }

        private static string FormatClassHeader(INamedTypeSymbol symbol)
        {
            var identifier = new Identifier(symbol.Name);
            if (symbol.TypeParameters.IsEmpty)
            {
                return identifier.ToString();
            }

            var typeParams = String.Join(
                ", ",
                symbol.TypeParameters.Select(static tp => new Identifier(tp.Name))
            );
            return $"{identifier}<{typeParams}>";
        }
    }
}
