using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

[Generator(LanguageNames.CSharp)]
public sealed class EnterpriseBuilderGenerator : IIncrementalGenerator
{
    private const string AttributeNamespace =
        "MontrealComputerPerformanceClub.EnterpriseBuilderFactory";
    private const string InfrastructureNamespace =
        "MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure";
    private const string AttributeName = "EnterpriseBuilderAttribute";
    private const string AttributeFullName = $"{AttributeNamespace}.{AttributeName}";

    private const string BuilderSlotQualifiedName =
        $"global::{InfrastructureNamespace}.BuilderSlot";
    private const string EnterpriseBuilderInterfaceName = "IEnterpriseBuilder";
    private const string EnterpriseBuilderInterfaceQualifiedName =
        $"global::{InfrastructureNamespace}.{EnterpriseBuilderInterfaceName}";
    private const string ListBuilderQualifiedName = $"global::{AttributeNamespace}.ListBuilder";
    private const string DictionaryBuilderQualifiedName =
        $"global::{AttributeNamespace}.DictionaryBuilder";

    private static readonly SymbolDisplayFormat TypeDisplayFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions
                | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier
        );

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var targets = context
            .SyntaxProvider.ForAttributeWithMetadataName(
                AttributeFullName,
                predicate: static (node, _) => IsCandidateSyntax(node),
                transform: static (ctx, ct) => TransformTarget(ctx, ct)
            )
            .Where(static spec => spec is not null)
            .Select(static (spec, _) => spec!);

        context.RegisterSourceOutput(targets, static (spc, spec) =>
        {
            var source = RenderPartialHierarchy(spec);
            spc.AddSource(spec.HintName, SourceText.From(source, Encoding.UTF8));
        });
    }

    private static bool IsCandidateSyntax(SyntaxNode node)
    {
        if (node is not ClassDeclarationSyntax targetClass || !IsPartial(targetClass))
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

            if (current is not ClassDeclarationSyntax enclosingClass || !IsPartial(enclosingClass))
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsPartial(ClassDeclarationSyntax classDeclaration)
    {
        return classDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword);
    }

    private static BuilderSpec? TransformTarget(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken
    )
    {
        if (context.TargetSymbol is not INamedTypeSymbol targetSymbol)
        {
            return null;
        }

        if (targetSymbol.ContainingType is not { } outerModelSymbol)
        {
            return null;
        }

        var hierarchy = ImmutableArray.CreateBuilder<string>();
        var hintParts = ImmutableArray.CreateBuilder<string>();

        for (var current = targetSymbol; current is not null; current = current.ContainingType)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (
                current.TypeKind != TypeKind.Class
                || !AllDeclarationsArePartialClasses(current, cancellationToken)
            )
            {
                return null;
            }

            hierarchy.Add(FormatClassHeader(current));
            hintParts.Add(current.Arity > 0 ? $"{current.Name}_{current.Arity}" : current.Name);
        }

        hierarchy.Reverse();
        hintParts.Reverse();

        var properties = ExtractGetInitProperties(
            outerModelSymbol,
            targetSymbol,
            context.SemanticModel.Compilation,
            cancellationToken
        );

        var builderConstructorName = EscapeIdentifierIfNeeded(targetSymbol.Name);
        var outerModelTypeName = outerModelSymbol
            .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
            .ToDisplayString(TypeDisplayFormat);
        var builderFullTypeName = targetSymbol
            .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
            .ToDisplayString(TypeDisplayFormat);

        var explicitParameterlessCtor = targetSymbol.InstanceConstructors.FirstOrDefault(static c =>
            !c.IsImplicitlyDeclared && c.Parameters.IsEmpty
        );
        var explicitCopyCtor = targetSymbol.InstanceConstructors.FirstOrDefault(c =>
            !c.IsImplicitlyDeclared
            && c.Parameters.Length == 1
            && SymbolEqualityComparer.Default.Equals(c.Parameters[0].Type, outerModelSymbol)
        );

        var emitCopyConstructor = !outerModelSymbol.IsStatic && explicitCopyCtor is null;
        var emitParameterlessConstructor = emitCopyConstructor && explicitParameterlessCtor is null;
        var emitEnterpriseBuilderInterface =
            !outerModelSymbol.IsStatic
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

        var ns = targetSymbol.ContainingNamespace.IsGlobalNamespace
            ? String.Empty
            : targetSymbol.ContainingNamespace.ToDisplayString();

        var hintPrefix = String.IsNullOrEmpty(ns) ? String.Empty : $"{ns}.";
        var hintName = $"{hintPrefix}{String.Join(".", hintParts)}.g.cs";

        return new BuilderSpec(
            ns,
            hierarchy.ToImmutable(),
            builderConstructorName,
            outerModelTypeName,
            builderFullTypeName,
            emitParameterlessConstructor,
            emitCopyConstructor,
            emitEnterpriseBuilderInterface,
            properties,
            hintName
        );
    }

    private static ImmutableArray<BuilderPropertySpec> ExtractGetInitProperties(
        INamedTypeSymbol outerModelSymbol,
        INamedTypeSymbol builderSymbol,
        Compilation compilation,
        CancellationToken cancellationToken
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

        var reservedNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "source",
            "configure",
            "value",
        };

        foreach (var existingMember in builderSymbol.GetMembers())
        {
            if (!existingMember.IsImplicitlyDeclared)
            {
                reservedNames.Add(existingMember.Name);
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

                if (
                    property.IsStatic
                    || property.IsIndexer
                    || !property.ExplicitInterfaceImplementations.IsEmpty
                )
                {
                    continue;
                }

                if (
                    TryCreatePropertySpec(
                        property,
                        builderSymbol,
                        compilation,
                        reservedNames,
                        cancellationToken
                    ) is
                    { } propertySpec
                )
                {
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
                else if (
                    !property.IsOverride
                    && indexByName.TryGetValue(property.Name, out var shadowedIndex)
                )
                {
                    orderedSpecs[shadowedIndex] = null;
                    indexByName.Remove(property.Name);
                }
            }
        }

        var builder = ImmutableArray.CreateBuilder<BuilderPropertySpec>(orderedSpecs.Count);
        foreach (var spec in orderedSpecs)
        {
            if (spec.HasValue)
            {
                builder.Add(spec.Value);
            }
        }

        return builder.ToImmutable();
    }

    private static BuilderPropertySpec? TryCreatePropertySpec(
        IPropertySymbol property,
        INamedTypeSymbol builderSymbol,
        Compilation compilation,
        HashSet<string> reservedFieldNames,
        CancellationToken cancellationToken
    )
    {
        if (property.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal))
        {
            return null;
        }

        var getter = ResolveGetter(property);
        var setter = ResolveSetter(property);

        if (getter is null || setter is not { IsInitOnly: true })
        {
            return null;
        }

        if (
            !compilation.IsSymbolAccessibleWithin(getter, builderSymbol)
            || !compilation.IsSymbolAccessibleWithin(setter, builderSymbol)
        )
        {
            return null;
        }

        var accessibilityKeyword =
            property.DeclaredAccessibility == Accessibility.Internal ? "internal" : "public";

        var propertyIdentifier = EscapeIdentifierIfNeeded(property.Name);
        var withMethodIdentifier = EscapeIdentifierIfNeeded($"With{property.Name}");
        var camelName = ToCamelCase(property.Name);
        var parameterIdentifier = EscapeIdentifierIfNeeded(camelName);

        if (
            TryFindNestedBuilderType(
                property.Type,
                builderSymbol,
                compilation,
                cancellationToken
            ) is
            { } nestedBuilderSymbol
        )
        {
            var nonNullableSourceType = property.Type.WithNullableAnnotation(
                NullableAnnotation.NotAnnotated
            );
            var nullableSourceType = property.Type.WithNullableAnnotation(
                NullableAnnotation.Annotated
            );
            var nonNullableBuilderType = nestedBuilderSymbol.WithNullableAnnotation(
                NullableAnnotation.NotAnnotated
            );
            var nullableBuilderType = nestedBuilderSymbol.WithNullableAnnotation(
                NullableAnnotation.Annotated
            );

            var backingFieldName = AllocateBackingFieldName(camelName, reservedFieldNames);
            var nonNullableBuilderTypeName = nonNullableBuilderType.ToDisplayString(
                TypeDisplayFormat
            );

            return BuilderPropertySpec.CreateSlotBacked(
                accessibilityKeyword,
                slotSourceTypeName: nonNullableSourceType.ToDisplayString(TypeDisplayFormat),
                slotBuilderTypeName: nonNullableBuilderTypeName,
                sourceInputParameterTypeName: nullableSourceType.ToDisplayString(TypeDisplayFormat),
                emitSourceWithOverload: true,
                immutableArrayKind: ImmutableArrayKind.None,
                createSlotBuilderExpression: String.Empty,
                promoteSlotBuilderExpression: String.Empty,
                backingFieldIdentifier: EscapeIdentifierIfNeeded(backingFieldName),
                propertyIdentifier,
                withMethodIdentifier,
                parameterIdentifier
            );
        }

        if (
            TryCreateCollectionPropertySpec(
                property.Type,
                accessibilityKeyword,
                camelName,
                propertyIdentifier,
                withMethodIdentifier,
                parameterIdentifier,
                builderSymbol,
                compilation,
                reservedFieldNames,
                cancellationToken
            ) is
            { } collectionSpec
        )
        {
            return collectionSpec;
        }

        var builderPropertyType =
            property.Type.IsValueType
            || property.Type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer
                ? property.Type
                : property.Type.WithNullableAnnotation(NullableAnnotation.Annotated);

        var typeName = builderPropertyType.ToDisplayString(TypeDisplayFormat);

        return BuilderPropertySpec.CreateScalar(
            accessibilityKeyword,
            typeName,
            propertyIdentifier,
            withMethodIdentifier,
            parameterIdentifier
        );
    }

    private static BuilderPropertySpec? TryCreateCollectionPropertySpec(
        ITypeSymbol propertyType,
        string accessibilityKeyword,
        string camelName,
        string propertyIdentifier,
        string withMethodIdentifier,
        string parameterIdentifier,
        INamedTypeSymbol builderSymbol,
        Compilation compilation,
        HashSet<string> reservedFieldNames,
        CancellationToken cancellationToken
    )
    {
        if (TryClassifyCollectionType(propertyType) is not { } collectionInfo)
        {
            return null;
        }

        var backingFieldIdentifier = EscapeIdentifierIfNeeded(
            AllocateBackingFieldName(camelName, reservedFieldNames)
        );

        var nestedElementBuilder = TryFindNestedBuilderType(
            collectionInfo.ElementOrValueType,
            builderSymbol,
            compilation,
            cancellationToken
        );

        if (collectionInfo.Kind == CollectionKind.List)
        {
            string slotSourceTypeName;
            string sourceInputParameterTypeName;

            if (collectionInfo.ImmutableArrayKind != ImmutableArrayKind.None)
            {
                var elementDisplay = collectionInfo.ElementOrValueType.ToDisplayString(
                    TypeDisplayFormat
                );
                slotSourceTypeName =
                    $"global::System.Collections.Generic.IReadOnlyList<{elementDisplay}>";
                var immutableArrayDisplay =
                    $"global::System.Collections.Immutable.ImmutableArray<{elementDisplay}>";
                sourceInputParameterTypeName =
                    collectionInfo.ImmutableArrayKind == ImmutableArrayKind.NullableValueType
                        ? $"{immutableArrayDisplay}?"
                        : immutableArrayDisplay;
            }
            else
            {
                slotSourceTypeName = propertyType
                    .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                    .ToDisplayString(TypeDisplayFormat);
                sourceInputParameterTypeName = propertyType
                    .WithNullableAnnotation(NullableAnnotation.Annotated)
                    .ToDisplayString(TypeDisplayFormat);
            }

            if (nestedElementBuilder is not null)
            {
                var nonNullableElementSource = collectionInfo
                    .ElementOrValueType.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                    .ToDisplayString(TypeDisplayFormat);
                var nonNullableElementBuilder = nestedElementBuilder
                    .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                    .ToDisplayString(TypeDisplayFormat);

                var slotBuilderTypeName =
                    $"{ListBuilderQualifiedName}<{nonNullableElementSource}, {nonNullableElementBuilder}>";

                return BuilderPropertySpec.CreateSlotBacked(
                    accessibilityKeyword,
                    slotSourceTypeName,
                    slotBuilderTypeName,
                    sourceInputParameterTypeName,
                    emitSourceWithOverload: true,
                    collectionInfo.ImmutableArrayKind,
                    createSlotBuilderExpression: $"new {slotBuilderTypeName}()",
                    promoteSlotBuilderExpression: $"new {slotBuilderTypeName}(source)",
                    backingFieldIdentifier,
                    propertyIdentifier,
                    withMethodIdentifier,
                    parameterIdentifier
                );
            }
            else
            {
                var elementTypeName = collectionInfo.ElementOrValueType.ToDisplayString(
                    TypeDisplayFormat
                );
                var slotBuilderTypeName = $"{ListBuilderQualifiedName}<{elementTypeName}>";
                var emitSourceWithOverload = !String.Equals(
                    $"{slotBuilderTypeName}?",
                    sourceInputParameterTypeName,
                    StringComparison.Ordinal
                );

                return BuilderPropertySpec.CreateSlotBacked(
                    accessibilityKeyword,
                    slotSourceTypeName,
                    slotBuilderTypeName,
                    sourceInputParameterTypeName,
                    emitSourceWithOverload,
                    collectionInfo.ImmutableArrayKind,
                    createSlotBuilderExpression: $"new {slotBuilderTypeName}()",
                    promoteSlotBuilderExpression: $"new {slotBuilderTypeName}(source)",
                    backingFieldIdentifier,
                    propertyIdentifier,
                    withMethodIdentifier,
                    parameterIdentifier
                );
            }
        }
        else
        {
            var keyTypeName = collectionInfo
                .KeyType!.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                .ToDisplayString(TypeDisplayFormat);
            var slotSourceTypeName = propertyType
                .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                .ToDisplayString(TypeDisplayFormat);
            var sourceInputParameterTypeName = propertyType
                .WithNullableAnnotation(NullableAnnotation.Annotated)
                .ToDisplayString(TypeDisplayFormat);

            var comparerArg = collectionInfo.DictionaryComparerPropertyName is { } comparerProp
                ? $", source.{comparerProp}"
                : String.Empty;

            if (nestedElementBuilder is not null)
            {
                var nonNullableValueSource = collectionInfo
                    .ElementOrValueType.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                    .ToDisplayString(TypeDisplayFormat);
                var nonNullableValueBuilder = nestedElementBuilder
                    .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                    .ToDisplayString(TypeDisplayFormat);

                var slotBuilderTypeName =
                    $"{DictionaryBuilderQualifiedName}<{keyTypeName}, {nonNullableValueSource}, {nonNullableValueBuilder}>";

                return BuilderPropertySpec.CreateSlotBacked(
                    accessibilityKeyword,
                    slotSourceTypeName,
                    slotBuilderTypeName,
                    sourceInputParameterTypeName,
                    emitSourceWithOverload: true,
                    ImmutableArrayKind.None,
                    createSlotBuilderExpression: $"new {slotBuilderTypeName}()",
                    promoteSlotBuilderExpression: $"new {slotBuilderTypeName}(source{comparerArg})",
                    backingFieldIdentifier,
                    propertyIdentifier,
                    withMethodIdentifier,
                    parameterIdentifier
                );
            }
            else
            {
                var valueTypeName = collectionInfo.ElementOrValueType.ToDisplayString(
                    TypeDisplayFormat
                );
                var slotBuilderTypeName =
                    $"{DictionaryBuilderQualifiedName}<{keyTypeName}, {valueTypeName}>";
                var emitSourceWithOverload = !String.Equals(
                    $"{slotBuilderTypeName}?",
                    sourceInputParameterTypeName,
                    StringComparison.Ordinal
                );

                return BuilderPropertySpec.CreateSlotBacked(
                    accessibilityKeyword,
                    slotSourceTypeName,
                    slotBuilderTypeName,
                    sourceInputParameterTypeName,
                    emitSourceWithOverload,
                    ImmutableArrayKind.None,
                    createSlotBuilderExpression: $"new {slotBuilderTypeName}()",
                    promoteSlotBuilderExpression: $"new {slotBuilderTypeName}(source{comparerArg})",
                    backingFieldIdentifier,
                    propertyIdentifier,
                    withMethodIdentifier,
                    parameterIdentifier
                );
            }
        }
    }

    private static CollectionTypeInfo? TryClassifyCollectionType(ITypeSymbol propertyType)
    {
        if (propertyType.SpecialType == SpecialType.System_String)
        {
            return null;
        }

        if (propertyType is IArrayTypeSymbol arrayType)
        {
            if (
                arrayType.Rank != 1
                || arrayType.ElementType.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer
            )
            {
                return null;
            }

            return new CollectionTypeInfo(
                CollectionKind.List,
                keyType: null,
                elementOrValueType: arrayType.ElementType,
                ImmutableArrayKind.None,
                dictionaryComparerPropertyName: null
            );
        }

        if (
            propertyType is INamedTypeSymbol
            {
                OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
                TypeArguments.Length: 1
            } nullableType
        )
        {
            if (
                nullableType.TypeArguments[0] is INamedTypeSymbol innerNamed
                && IsImmutableArrayType(innerNamed)
                && innerNamed.TypeArguments[0].TypeKind
                    is not (TypeKind.Pointer or TypeKind.FunctionPointer)
            )
            {
                return new CollectionTypeInfo(
                    CollectionKind.List,
                    keyType: null,
                    elementOrValueType: innerNamed.TypeArguments[0],
                    ImmutableArrayKind.NullableValueType,
                    dictionaryComparerPropertyName: null
                );
            }

            return null;
        }

        if (propertyType is not INamedTypeSymbol { IsGenericType: true } namedType)
        {
            return null;
        }

        foreach (var typeArg in namedType.TypeArguments)
        {
            if (typeArg.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer)
            {
                return null;
            }
        }

        var originalDef = namedType.OriginalDefinition;
        if (
            originalDef.ContainingType is not null
            || originalDef.ContainingNamespace.IsGlobalNamespace
        )
        {
            return null;
        }

        var ns = originalDef.ContainingNamespace.ToDisplayString();
        var name = originalDef.Name;

        if (originalDef.Arity == 1)
        {
            if (IsImmutableArrayType(namedType))
            {
                return new CollectionTypeInfo(
                    CollectionKind.List,
                    keyType: null,
                    elementOrValueType: namedType.TypeArguments[0],
                    ImmutableArrayKind.ValueType,
                    dictionaryComparerPropertyName: null
                );
            }

            if (IsKnownSingleElementCollectionType(ns, name))
            {
                return new CollectionTypeInfo(
                    CollectionKind.List,
                    keyType: null,
                    elementOrValueType: namedType.TypeArguments[0],
                    ImmutableArrayKind.None,
                    dictionaryComparerPropertyName: null
                );
            }

            return null;
        }

        if (originalDef.Arity == 2 && TryMatchKnownDictionaryType(ns, name, out var comparerProp))
        {
            return new CollectionTypeInfo(
                CollectionKind.Dictionary,
                keyType: namedType.TypeArguments[0],
                elementOrValueType: namedType.TypeArguments[1],
                ImmutableArrayKind.None,
                dictionaryComparerPropertyName: comparerProp
            );
        }

        return null;
    }

    private static bool IsImmutableArrayType(INamedTypeSymbol namedType)
    {
        var originalDef = namedType.OriginalDefinition;
        return originalDef.Arity == 1
            && originalDef.ContainingType is null
            && String.Equals(originalDef.Name, "ImmutableArray", StringComparison.Ordinal)
            && !originalDef.ContainingNamespace.IsGlobalNamespace
            && String.Equals(
                originalDef.ContainingNamespace.ToDisplayString(),
                "System.Collections.Immutable",
                StringComparison.Ordinal
            );
    }

    private static bool IsKnownSingleElementCollectionType(string ns, string name)
    {
        return ns switch
        {
            "System.Collections.Generic" => name
                is "List"
                    or "IList"
                    or "IReadOnlyList"
                    or "ICollection"
                    or "IReadOnlyCollection"
                    or "IEnumerable"
                    or "HashSet"
                    or "SortedSet"
                    or "ISet"
                    or "IReadOnlySet",
            "System.Collections.ObjectModel" => name is "Collection" or "ReadOnlyCollection",
            "System.Collections.Immutable" => name
                is "ImmutableList"
                    or "IImmutableList"
                    or "ImmutableHashSet"
                    or "ImmutableSortedSet"
                    or "IImmutableSet",
            "System.Collections.Frozen" => String.Equals(
                name,
                "FrozenSet",
                StringComparison.Ordinal
            ),
            _ => false,
        };
    }

    private static bool TryMatchKnownDictionaryType(
        string ns,
        string name,
        out string? comparerPropertyName
    )
    {
        comparerPropertyName = null;

        switch (ns)
        {
            case "System.Collections.Generic":
                if (String.Equals(name, "Dictionary", StringComparison.Ordinal))
                {
                    comparerPropertyName = "Comparer";
                    return true;
                }

                return name
                    is "IDictionary"
                        or "IReadOnlyDictionary"
                        or "SortedDictionary"
                        or "SortedList";

            case "System.Collections.ObjectModel":
                return String.Equals(name, "ReadOnlyDictionary", StringComparison.Ordinal);

            case "System.Collections.Concurrent":
                if (String.Equals(name, "ConcurrentDictionary", StringComparison.Ordinal))
                {
                    comparerPropertyName = "Comparer";
                    return true;
                }

                return false;

            case "System.Collections.Immutable":
                if (String.Equals(name, "ImmutableDictionary", StringComparison.Ordinal))
                {
                    comparerPropertyName = "KeyComparer";
                    return true;
                }

                return name is "ImmutableSortedDictionary" or "IImmutableDictionary";

            case "System.Collections.Frozen":
                if (String.Equals(name, "FrozenDictionary", StringComparison.Ordinal))
                {
                    comparerPropertyName = "Comparer";
                    return true;
                }

                return false;

            default:
                return false;
        }
    }

    private static INamedTypeSymbol? TryFindNestedBuilderType(
        ITypeSymbol propertyType,
        INamedTypeSymbol currentBuilderSymbol,
        Compilation compilation,
        CancellationToken cancellationToken
    )
    {
        if (
            propertyType is not INamedTypeSymbol namedPropertyType
            || namedPropertyType.TypeKind != TypeKind.Class
            || namedPropertyType.IsStatic
        )
        {
            return null;
        }

        INamedTypeSymbol? matchedBuilder = null;

        foreach (var nestedType in namedPropertyType.GetTypeMembers())
        {
            if (
                nestedType.TypeKind != TypeKind.Class
                || nestedType.Arity != 0
                || !HasEnterpriseBuilderAttribute(nestedType)
            )
            {
                continue;
            }

            if (!compilation.IsSymbolAccessibleWithin(nestedType, currentBuilderSymbol))
            {
                continue;
            }

            if (!IsValidBuilderTargetHierarchy(nestedType, cancellationToken))
            {
                continue;
            }

            if (!ImplementsOrWillEmitEnterpriseBuilderInterface(nestedType, namedPropertyType))
            {
                continue;
            }

            if (matchedBuilder is not null)
            {
                // Ambiguous if a type defines multiple nested [EnterpriseBuilder] classes
                return null;
            }

            matchedBuilder = nestedType;
        }

        return matchedBuilder;
    }

    private static bool HasEnterpriseBuilderAttribute(INamedTypeSymbol symbol)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            var attrClass = attribute.AttributeClass;
            if (
                attrClass is not null
                && String.Equals(attrClass.Name, AttributeName, StringComparison.Ordinal)
                && !attrClass.ContainingNamespace.IsGlobalNamespace
                && String.Equals(
                    attrClass.ContainingNamespace.ToDisplayString(),
                    AttributeNamespace,
                    StringComparison.Ordinal
                )
            )
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsValidBuilderTargetHierarchy(
        INamedTypeSymbol nestedBuilderSymbol,
        CancellationToken cancellationToken
    )
    {
        // Types imported from metadata (another compiled assembly) are already validated and emitted
        if (nestedBuilderSymbol.DeclaringSyntaxReferences.IsEmpty)
        {
            return true;
        }

        for (
            var current = nestedBuilderSymbol;
            current is not null;
            current = current.ContainingType
        )
        {
            if (
                current.TypeKind != TypeKind.Class
                || !AllDeclarationsArePartialClasses(current, cancellationToken)
            )
            {
                return false;
            }
        }

        return true;
    }

    private static bool ImplementsOrWillEmitEnterpriseBuilderInterface(
        INamedTypeSymbol nestedBuilderSymbol,
        INamedTypeSymbol sourceModelSymbol
    )
    {
        if (nestedBuilderSymbol.DeclaringSyntaxReferences.IsEmpty)
        {
            foreach (var iface in nestedBuilderSymbol.AllInterfaces)
            {
                if (
                    iface.Arity == 2
                    && String.Equals(
                        iface.Name,
                        EnterpriseBuilderInterfaceName,
                        StringComparison.Ordinal
                    )
                    && !iface.ContainingNamespace.IsGlobalNamespace
                    && String.Equals(
                        iface.ContainingNamespace.ToDisplayString(),
                        InfrastructureNamespace,
                        StringComparison.Ordinal
                    )
                    && SymbolEqualityComparer.Default.Equals(
                        iface.TypeArguments[0],
                        sourceModelSymbol
                    )
                    && SymbolEqualityComparer.Default.Equals(
                        iface.TypeArguments[1],
                        nestedBuilderSymbol
                    )
                )
                {
                    return true;
                }
            }

            return false;
        }

        if (sourceModelSymbol.IsStatic)
        {
            return false;
        }

        var explicitParameterless = nestedBuilderSymbol.InstanceConstructors.FirstOrDefault(
            static c => !c.IsImplicitlyDeclared && c.Parameters.IsEmpty
        );
        var explicitCopy = nestedBuilderSymbol.InstanceConstructors.FirstOrDefault(c =>
            !c.IsImplicitlyDeclared
            && c.Parameters.Length == 1
            && SymbolEqualityComparer.Default.Equals(c.Parameters[0].Type, sourceModelSymbol)
        );

        var emitCopy = explicitCopy is null;
        var emitParameterless = emitCopy && explicitParameterless is null;

        var hasUsableParameterless =
            emitParameterless
            || (
                explicitParameterless is not null
                && explicitParameterless.DeclaredAccessibility != Accessibility.Private
            );
        var hasUsableCopy =
            emitCopy
            || (
                explicitCopy is not null
                && explicitCopy.DeclaredAccessibility != Accessibility.Private
            );

        return hasUsableParameterless && hasUsableCopy;
    }

    private static string AllocateBackingFieldName(
        string camelName,
        HashSet<string> reservedFieldNames
    )
    {
        var baseStem = camelName.TrimStart('_');
        if (String.IsNullOrEmpty(baseStem))
        {
            baseStem = "field";
        }

        var candidate = $"_{baseStem}";
        var suffix = 1;
        while (!reservedFieldNames.Add(candidate))
        {
            candidate = $"_{baseStem}{suffix}";
            suffix++;
        }

        return candidate;
    }

    private static IMethodSymbol? ResolveGetter(IPropertySymbol property)
    {
        for (var current = property; current is not null; current = current.OverriddenProperty)
        {
            if (current.GetMethod is { } getter)
            {
                return getter;
            }
        }

        return null;
    }

    private static IMethodSymbol? ResolveSetter(IPropertySymbol property)
    {
        for (var current = property; current is not null; current = current.OverriddenProperty)
        {
            if (current.SetMethod is { } setter)
            {
                return setter;
            }
        }

        return null;
    }

    private static string ToCamelCase(string name)
    {
        if (String.IsNullOrEmpty(name) || !Char.IsUpper(name[0]))
        {
            return String.IsNullOrEmpty(name) ? "value" : name;
        }

        var chars = name.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (!Char.IsUpper(chars[i]))
            {
                break;
            }

            var hasNext = i + 1 < chars.Length;
            if (i > 0 && hasNext && !Char.IsUpper(chars[i + 1]))
            {
                break;
            }

            chars[i] = Char.ToLowerInvariant(chars[i]);
        }

        return new string(chars);
    }

    private static bool AllDeclarationsArePartialClasses(
        INamedTypeSymbol symbol,
        CancellationToken cancellationToken
    )
    {
        if (symbol.DeclaringSyntaxReferences.IsEmpty)
        {
            return false;
        }

        foreach (var syntaxRef in symbol.DeclaringSyntaxReferences)
        {
            if (
                syntaxRef.GetSyntax(cancellationToken) is not ClassDeclarationSyntax classDecl
                || !IsPartial(classDecl)
            )
            {
                return false;
            }
        }

        return true;
    }

    private static string FormatClassHeader(INamedTypeSymbol symbol)
    {
        var identifier = EscapeIdentifierIfNeeded(symbol.Name);
        if (symbol.TypeParameters.IsEmpty)
        {
            return identifier;
        }

        var typeParams = String.Join(
            ", ",
            symbol.TypeParameters.Select(static tp => EscapeIdentifierIfNeeded(tp.Name))
        );
        return $"{identifier}<{typeParams}>";
    }

    private static string EscapeIdentifierIfNeeded(string name)
    {
        return SyntaxFacts.GetKeywordKind(name) switch
        {
            SyntaxKind.None => name,
            _ => $"@{name}",
        };
    }

    private static string RenderPartialHierarchy(BuilderSpec spec)
    {
        var source = new CSharpSourceBuilder();
        source.AppendLine("// <auto-generated/>");
        source.AppendLine("#nullable enable");
        source.AppendLine();

        if (!String.IsNullOrEmpty(spec.Namespace))
        {
            source.AppendLine($"namespace {spec.Namespace}");
            source.OpenBrace();
        }

        var builderTypeHeader = spec.TypeHierarchy[spec.TypeHierarchy.Length - 1];
        var builderInterfaceTypeName = spec.EmitEnterpriseBuilderInterface
            ? $"{EnterpriseBuilderInterfaceQualifiedName}<{spec.OuterModelTypeName}, {spec.BuilderFullTypeName}>"
            : String.Empty;

        for (var i = 0; i < spec.TypeHierarchy.Length; i++)
        {
            var typeHeader = spec.TypeHierarchy[i];
            if (
                i == spec.TypeHierarchy.Length - 1
                && !String.IsNullOrEmpty(builderInterfaceTypeName)
            )
            {
                source.AppendLine($"partial class {typeHeader} : {builderInterfaceTypeName}");
            }
            else
            {
                source.AppendLine($"partial class {typeHeader}");
            }

            source.OpenBrace();
        }

        var wroteAnyMember = false;

        foreach (var prop in spec.Properties)
        {
            if (!prop.IsSlotBacked)
            {
                continue;
            }

            source.AppendLine($"private {BuilderSlotQualifiedName}<");
            using (source.EnterIndent())
            {
                source.AppendLine($"{prop.SlotSourceTypeName},");
                source.AppendLine(prop.SlotBuilderTypeName);
            }
            source.AppendLine($"> {prop.BackingFieldIdentifier};");

            wroteAnyMember = true;
        }

        if (spec.EmitParameterlessConstructor)
        {
            if (wroteAnyMember)
            {
                source.AppendLine();
            }

            using (source.EnterBlock($"public {spec.BuilderConstructorName}()")) { }

            wroteAnyMember = true;
        }

        if (spec.EmitCopyConstructor)
        {
            if (wroteAnyMember)
            {
                source.AppendLine();
            }

            using (
                source.EnterBlock(
                    $"public {spec.BuilderConstructorName}({spec.OuterModelTypeName} source)"
                )
            )
            {
                using (source.EnterBlock("if (source is null)"))
                {
                    source.AppendLine(
                        "throw new global::System.ArgumentNullException(nameof(source));"
                    );
                }

                if (spec.Properties.Length > 0)
                {
                    source.AppendLine();

                    foreach (var prop in spec.Properties)
                    {
                        if (prop.IsSlotBacked)
                        {
                            var sourceAccess = $"source.{prop.PropertyIdentifier}";
                            source.AppendLine(
                                $"{prop.BackingFieldIdentifier} = {prop.FormatSourceToSlotExpression(sourceAccess)};"
                            );
                        }
                        else
                        {
                            var targetPrefix = String.Equals(
                                prop.PropertyIdentifier,
                                "source",
                                StringComparison.Ordinal
                            )
                                ? "this."
                                : String.Empty;

                            source.AppendLine(
                                $"{targetPrefix}{prop.PropertyIdentifier} = source.{prop.PropertyIdentifier};"
                            );
                        }
                    }
                }
            }

            wroteAnyMember = true;
        }

        if (spec.Properties.Length > 0)
        {
            for (var i = 0; i < spec.Properties.Length; i++)
            {
                if (wroteAnyMember || i > 0)
                {
                    source.AppendLine();
                }

                var prop = spec.Properties[i];
                if (prop.IsSlotBacked)
                {
                    RenderSlotBackedProperty(source, prop);
                }
                else
                {
                    source.AppendLine(
                        $$"""{{prop.AccessibilityKeyword}} {{prop.TypeName}} {{prop.PropertyIdentifier}} { get; set; }"""
                    );
                }

                wroteAnyMember = true;
            }

            foreach (var prop in spec.Properties)
            {
                if (prop.IsSlotBacked)
                {
                    RenderSlotBackedWithMethods(source, builderTypeHeader, prop);
                }
                else
                {
                    RenderScalarWithMethod(source, builderTypeHeader, prop);
                }
            }
        }

        if (!String.IsNullOrEmpty(builderInterfaceTypeName))
        {
            if (wroteAnyMember)
            {
                source.AppendLine();
            }

            using (
                source.EnterBlock($"static {builderTypeHeader} {builderInterfaceTypeName}.Create()")
            )
            {
                source.AppendLine($"return new {builderTypeHeader}();");
            }

            source.AppendLine();
            using (
                source.EnterBlock(
                    $"static {builderTypeHeader} {builderInterfaceTypeName}.Create({spec.OuterModelTypeName} source)"
                )
            )
            {
                source.AppendLine($"return new {builderTypeHeader}(source);");
            }
        }

        for (var i = 0; i < spec.TypeHierarchy.Length; i++)
        {
            source.CloseBrace();
        }

        if (!String.IsNullOrEmpty(spec.Namespace))
        {
            source.CloseBrace();
        }

        return source.ToString();
    }

    private static void RenderSlotBackedProperty(
        CSharpSourceBuilder source,
        BuilderPropertySpec prop
    )
    {
        using (
            source.EnterBlock(
                $"{prop.AccessibilityKeyword} {prop.TypeName} {prop.PropertyIdentifier}"
            )
        )
        {
            if (String.IsNullOrEmpty(prop.PromoteSlotBuilderExpression))
            {
                source.AppendLine(
                    $"get => {BuilderSlotQualifiedName}.GetOrPromote(ref {prop.BackingFieldIdentifier});"
                );
            }
            else
            {
                source.AppendLine($"get => {BuilderSlotQualifiedName}.GetOrPromote(");
                using (source.EnterIndent())
                {
                    source.AppendLine($"ref {prop.BackingFieldIdentifier},");
                    source.AppendLine($"static source => {prop.PromoteSlotBuilderExpression}");
                }

                source.AppendLine(");");
            }

            source.AppendLine($"set => {prop.BackingFieldIdentifier} = value;");
        }
    }

    private static void RenderScalarWithMethod(
        CSharpSourceBuilder source,
        string builderTypeHeader,
        BuilderPropertySpec prop
    )
    {
        source.AppendLine();
        using (
            source.EnterBlock(
                $"{prop.AccessibilityKeyword} {builderTypeHeader} {prop.WithMethodIdentifier}({prop.TypeName} {prop.ParameterIdentifier})"
            )
        )
        {
            var targetPrefix = String.Equals(
                prop.PropertyIdentifier,
                prop.ParameterIdentifier,
                StringComparison.Ordinal
            )
                ? "this."
                : String.Empty;

            source.AppendLine(
                $"{targetPrefix}{prop.PropertyIdentifier} = {prop.ParameterIdentifier};"
            );
            source.AppendLine("return this;");
        }
    }

    private static void RenderSlotBackedWithMethods(
        CSharpSourceBuilder source,
        string builderTypeHeader,
        BuilderPropertySpec prop
    )
    {
        // 1. WithProp(TExposedBuilder? prop) - prioritized for null/empty collection literal disambiguation
        source.AppendLine();
        source.AppendLine(
            "[global::System.Runtime.CompilerServices.OverloadResolutionPriority(1)]"
        );
        using (
            source.EnterBlock(
                $"{prop.AccessibilityKeyword} {builderTypeHeader} {prop.WithMethodIdentifier}({prop.TypeName} {prop.ParameterIdentifier})"
            )
        )
        {
            source.AppendLine($"{prop.BackingFieldIdentifier} = {prop.ParameterIdentifier};");
            source.AppendLine("return this;");
        }

        // 2. WithProp(TSource? prop) - stores source value directly in CoW slot
        if (prop.EmitSourceWithOverload)
        {
            source.AppendLine();
            using (
                source.EnterBlock(
                    $"{prop.AccessibilityKeyword} {builderTypeHeader} {prop.WithMethodIdentifier}({prop.SourceInputParameterTypeName} {prop.ParameterIdentifier})"
                )
            )
            {
                source.AppendLine(
                    $"{prop.BackingFieldIdentifier} = {prop.FormatSourceToSlotExpression(prop.ParameterIdentifier)};"
                );
                source.AppendLine("return this;");
            }
        }

        // 3. WithProp(Action<TSlotBuilder> configure) - auto-instantiates or promotes CoW slot
        source.AppendLine();
        using (
            source.EnterBlock(
                $"{prop.AccessibilityKeyword} {builderTypeHeader} {prop.WithMethodIdentifier}(global::System.Action<{prop.SlotBuilderTypeName}> configure)"
            )
        )
        {
            using (source.EnterBlock("if (configure is null)"))
            {
                source.AppendLine(
                    "throw new global::System.ArgumentNullException(nameof(configure));"
                );
            }

            source.AppendLine();
            if (String.IsNullOrEmpty(prop.CreateSlotBuilderExpression))
            {
                source.AppendLine("configure(");
                using (source.EnterIndent())
                {
                    source.AppendLine(
                        $"{BuilderSlotQualifiedName}.GetOrInitialize(ref {prop.BackingFieldIdentifier})"
                    );
                }

                source.AppendLine(");");
            }
            else
            {
                source.AppendLine("configure(");
                using (source.EnterIndent())
                {
                    source.AppendLine($"{BuilderSlotQualifiedName}.GetOrInitialize(");
                    using (source.EnterIndent())
                    {
                        source.AppendLine($"ref {prop.BackingFieldIdentifier},");
                        source.AppendLine($"static () => {prop.CreateSlotBuilderExpression},");
                        source.AppendLine($"static source => {prop.PromoteSlotBuilderExpression}");
                    }

                    source.AppendLine(")");
                }

                source.AppendLine(");");
            }

            source.AppendLine("return this;");
        }
    }

    private enum CollectionKind
    {
        List,
        Dictionary,
    }

    private enum ImmutableArrayKind
    {
        None,
        ValueType,
        NullableValueType,
    }

    private readonly struct CollectionTypeInfo(
        CollectionKind kind,
        ITypeSymbol? keyType,
        ITypeSymbol elementOrValueType,
        ImmutableArrayKind immutableArrayKind,
        string? dictionaryComparerPropertyName
    )
    {
        public CollectionKind Kind { get; } = kind;
        public ITypeSymbol? KeyType { get; } = keyType;
        public ITypeSymbol ElementOrValueType { get; } = elementOrValueType;
        public ImmutableArrayKind ImmutableArrayKind { get; } = immutableArrayKind;
        public string? DictionaryComparerPropertyName { get; } = dictionaryComparerPropertyName;
    }

    private readonly struct BuilderPropertySpec(
        string accessibilityKeyword,
        string typeName,
        string propertyIdentifier,
        string withMethodIdentifier,
        string parameterIdentifier,
        bool isSlotBacked,
        string slotSourceTypeName,
        string slotBuilderTypeName,
        string sourceInputParameterTypeName,
        bool emitSourceWithOverload,
        ImmutableArrayKind immutableArrayKind,
        string createSlotBuilderExpression,
        string promoteSlotBuilderExpression,
        string backingFieldIdentifier
    ) : IEquatable<BuilderPropertySpec>
    {
        public string AccessibilityKeyword { get; } = accessibilityKeyword;
        public string TypeName { get; } = typeName;
        public string PropertyIdentifier { get; } = propertyIdentifier;
        public string WithMethodIdentifier { get; } = withMethodIdentifier;
        public string ParameterIdentifier { get; } = parameterIdentifier;
        public bool IsSlotBacked { get; } = isSlotBacked;
        public string SlotSourceTypeName { get; } = slotSourceTypeName;
        public string SlotBuilderTypeName { get; } = slotBuilderTypeName;
        public string SourceInputParameterTypeName { get; } = sourceInputParameterTypeName;
        public bool EmitSourceWithOverload { get; } = emitSourceWithOverload;
        public ImmutableArrayKind ImmutableArrayKind { get; } = immutableArrayKind;
        public string CreateSlotBuilderExpression { get; } = createSlotBuilderExpression;
        public string PromoteSlotBuilderExpression { get; } = promoteSlotBuilderExpression;
        public string BackingFieldIdentifier { get; } = backingFieldIdentifier;

        public string FormatSourceToSlotExpression(string sourceExpression)
        {
            return ImmutableArrayKind switch
            {
                ImmutableArrayKind.ValueType =>
                    $"{sourceExpression}.IsDefault ? null : ({SlotSourceTypeName}){sourceExpression}",
                ImmutableArrayKind.NullableValueType =>
                    $"{sourceExpression}.HasValue && !{sourceExpression}.Value.IsDefault ? ({SlotSourceTypeName}){sourceExpression}.Value : null",
                _ => sourceExpression,
            };
        }

        public static BuilderPropertySpec CreateScalar(
            string accessibilityKeyword,
            string typeName,
            string propertyIdentifier,
            string withMethodIdentifier,
            string parameterIdentifier
        )
        {
            return new BuilderPropertySpec(
                accessibilityKeyword,
                typeName,
                propertyIdentifier,
                withMethodIdentifier,
                parameterIdentifier,
                isSlotBacked: false,
                slotSourceTypeName: String.Empty,
                slotBuilderTypeName: String.Empty,
                sourceInputParameterTypeName: String.Empty,
                emitSourceWithOverload: false,
                immutableArrayKind: ImmutableArrayKind.None,
                createSlotBuilderExpression: String.Empty,
                promoteSlotBuilderExpression: String.Empty,
                backingFieldIdentifier: String.Empty
            );
        }

        public static BuilderPropertySpec CreateSlotBacked(
            string accessibilityKeyword,
            string slotSourceTypeName,
            string slotBuilderTypeName,
            string sourceInputParameterTypeName,
            bool emitSourceWithOverload,
            ImmutableArrayKind immutableArrayKind,
            string createSlotBuilderExpression,
            string promoteSlotBuilderExpression,
            string backingFieldIdentifier,
            string propertyIdentifier,
            string withMethodIdentifier,
            string parameterIdentifier
        )
        {
            return new BuilderPropertySpec(
                accessibilityKeyword,
                typeName: $"{slotBuilderTypeName}?",
                propertyIdentifier,
                withMethodIdentifier,
                parameterIdentifier,
                isSlotBacked: true,
                slotSourceTypeName,
                slotBuilderTypeName,
                sourceInputParameterTypeName,
                emitSourceWithOverload,
                immutableArrayKind,
                createSlotBuilderExpression,
                promoteSlotBuilderExpression,
                backingFieldIdentifier
            );
        }

        public bool Equals(BuilderPropertySpec other)
        {
            return String.Equals(
                    AccessibilityKeyword,
                    other.AccessibilityKeyword,
                    StringComparison.Ordinal
                )
                && String.Equals(TypeName, other.TypeName, StringComparison.Ordinal)
                && String.Equals(
                    PropertyIdentifier,
                    other.PropertyIdentifier,
                    StringComparison.Ordinal
                )
                && String.Equals(
                    WithMethodIdentifier,
                    other.WithMethodIdentifier,
                    StringComparison.Ordinal
                )
                && String.Equals(
                    ParameterIdentifier,
                    other.ParameterIdentifier,
                    StringComparison.Ordinal
                )
                && IsSlotBacked == other.IsSlotBacked
                && String.Equals(
                    SlotSourceTypeName,
                    other.SlotSourceTypeName,
                    StringComparison.Ordinal
                )
                && String.Equals(
                    SlotBuilderTypeName,
                    other.SlotBuilderTypeName,
                    StringComparison.Ordinal
                )
                && String.Equals(
                    SourceInputParameterTypeName,
                    other.SourceInputParameterTypeName,
                    StringComparison.Ordinal
                )
                && EmitSourceWithOverload == other.EmitSourceWithOverload
                && ImmutableArrayKind == other.ImmutableArrayKind
                && String.Equals(
                    CreateSlotBuilderExpression,
                    other.CreateSlotBuilderExpression,
                    StringComparison.Ordinal
                )
                && String.Equals(
                    PromoteSlotBuilderExpression,
                    other.PromoteSlotBuilderExpression,
                    StringComparison.Ordinal
                )
                && String.Equals(
                    BackingFieldIdentifier,
                    other.BackingFieldIdentifier,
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
            hashCode.Add(AccessibilityKeyword, StringComparer.Ordinal);
            hashCode.Add(TypeName, StringComparer.Ordinal);
            hashCode.Add(PropertyIdentifier, StringComparer.Ordinal);
            hashCode.Add(WithMethodIdentifier, StringComparer.Ordinal);
            hashCode.Add(ParameterIdentifier, StringComparer.Ordinal);
            hashCode.Add(IsSlotBacked);
            hashCode.Add(SlotSourceTypeName, StringComparer.Ordinal);
            hashCode.Add(SlotBuilderTypeName, StringComparer.Ordinal);
            hashCode.Add(SourceInputParameterTypeName, StringComparer.Ordinal);
            hashCode.Add(EmitSourceWithOverload);
            hashCode.Add((int)ImmutableArrayKind);
            hashCode.Add(CreateSlotBuilderExpression, StringComparer.Ordinal);
            hashCode.Add(PromoteSlotBuilderExpression, StringComparer.Ordinal);
            hashCode.Add(BackingFieldIdentifier, StringComparer.Ordinal);
            return hashCode.ToHashCode();
        }
    }

    private sealed class BuilderSpec(
        string ns,
        ImmutableArray<string> typeHierarchy,
        string builderConstructorName,
        string outerModelTypeName,
        string builderFullTypeName,
        bool emitParameterlessConstructor,
        bool emitCopyConstructor,
        bool emitEnterpriseBuilderInterface,
        ImmutableArray<BuilderPropertySpec> properties,
        string hintName
    ) : IEquatable<BuilderSpec>
    {
        public string Namespace { get; } = ns;
        public ImmutableArray<string> TypeHierarchy { get; } = typeHierarchy;
        public string BuilderConstructorName { get; } = builderConstructorName;
        public string OuterModelTypeName { get; } = outerModelTypeName;
        public string BuilderFullTypeName { get; } = builderFullTypeName;
        public bool EmitParameterlessConstructor { get; } = emitParameterlessConstructor;
        public bool EmitCopyConstructor { get; } = emitCopyConstructor;
        public bool EmitEnterpriseBuilderInterface { get; } = emitEnterpriseBuilderInterface;
        public ImmutableArray<BuilderPropertySpec> Properties { get; } = properties;
        public string HintName { get; } = hintName;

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
                && String.Equals(
                    BuilderConstructorName,
                    other.BuilderConstructorName,
                    StringComparison.Ordinal
                )
                && String.Equals(
                    OuterModelTypeName,
                    other.OuterModelTypeName,
                    StringComparison.Ordinal
                )
                && String.Equals(
                    BuilderFullTypeName,
                    other.BuilderFullTypeName,
                    StringComparison.Ordinal
                )
                && EmitParameterlessConstructor == other.EmitParameterlessConstructor
                && EmitCopyConstructor == other.EmitCopyConstructor
                && EmitEnterpriseBuilderInterface == other.EmitEnterpriseBuilderInterface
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
            hashCode.Add(BuilderConstructorName, StringComparer.Ordinal);
            hashCode.Add(OuterModelTypeName, StringComparer.Ordinal);
            hashCode.Add(BuilderFullTypeName, StringComparer.Ordinal);
            hashCode.Add(EmitParameterlessConstructor);
            hashCode.Add(EmitCopyConstructor);
            hashCode.Add(EmitEnterpriseBuilderInterface);
            foreach (var property in Properties)
            {
                hashCode.Add(property);
            }
            hashCode.Add(HintName, StringComparer.Ordinal);
            return hashCode.ToHashCode();
        }
    }
}
