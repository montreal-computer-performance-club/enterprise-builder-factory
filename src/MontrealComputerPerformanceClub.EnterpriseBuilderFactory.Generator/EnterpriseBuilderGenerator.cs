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
    private const string BuilderCollectionsQualifiedName =
        $"global::{InfrastructureNamespace}.BuilderCollections";
    private const string EnterpriseBuilderInterfaceName = "IEnterpriseBuilder";
    private const string EnterpriseBuilderInterfaceQualifiedName =
        $"global::{InfrastructureNamespace}.{EnterpriseBuilderInterfaceName}";
    private const string ListBuilderQualifiedName = $"global::{AttributeNamespace}.ListBuilder";
    private const string DictionaryBuilderQualifiedName =
        $"global::{AttributeNamespace}.DictionaryBuilder";

    private const string BuildMethodName = "Build";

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

        var compilation = context.SemanticModel.Compilation;
        var properties = ExtractGetInitProperties(
            outerModelSymbol,
            targetSymbol,
            compilation,
            cancellationToken,
            out var snapshotFieldIdentifier
        );
        var buildSupport = ResolveBuildSupport(targetSymbol, outerModelSymbol, compilation);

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
            emitBuildMethod: buildSupport == BuildSupport.Generated,
            snapshotFieldIdentifier,
            properties,
            hintName
        );
    }

    private static BuildSupport ResolveBuildSupport(
        INamedTypeSymbol builderSymbol,
        INamedTypeSymbol modelSymbol,
        Compilation compilation
    )
    {
        var declaredBuildMembers = builderSymbol.GetMembers(BuildMethodName);
        if (!declaredBuildMembers.IsEmpty)
        {
            // The builder brings its own Build; it stands in for the generated one when it has
            // the same shape.
            foreach (var member in declaredBuildMembers)
            {
                if (
                    member
                        is IMethodSymbol
                        {
                            IsStatic: false,
                            IsGenericMethod: false,
                            DeclaredAccessibility: Accessibility.Public,
                            Parameters.IsEmpty: true
                        } method
                    && SymbolEqualityComparer.Default.Equals(method.ReturnType, modelSymbol)
                )
                {
                    return BuildSupport.Declared;
                }
            }

            return BuildSupport.None;
        }

        if (modelSymbol.IsStatic || modelSymbol.IsAbstract)
        {
            return BuildSupport.None;
        }

        // A model property named Build becomes a builder property of that name.
        for (
            var current = modelSymbol;
            current is not null && current.SpecialType != SpecialType.System_Object;
            current = current.BaseType
        )
        {
            foreach (var member in current.GetMembers(BuildMethodName))
            {
                if (member is IPropertySymbol)
                {
                    return BuildSupport.None;
                }
            }
        }

        IMethodSymbol? constructor = null;
        foreach (var candidate in modelSymbol.InstanceConstructors)
        {
            if (
                candidate.Parameters.IsEmpty
                && compilation.IsSymbolAccessibleWithin(candidate, builderSymbol)
            )
            {
                constructor = candidate;
                break;
            }
        }

        if (constructor is null)
        {
            return BuildSupport.None;
        }

        foreach (var attribute in constructor.GetAttributes())
        {
            if (
                attribute.AttributeClass is { Name: "SetsRequiredMembersAttribute" } attributeClass
                && String.Equals(
                    attributeClass.ContainingNamespace.ToDisplayString(),
                    "System.Diagnostics.CodeAnalysis",
                    StringComparison.Ordinal
                )
            )
            {
                return BuildSupport.Generated;
            }
        }

        // An object initializer has to set every required member, and the generated one only sets
        // the properties the builder exposes.
        for (
            var current = modelSymbol;
            current is not null && current.SpecialType != SpecialType.System_Object;
            current = current.BaseType
        )
        {
            foreach (var member in current.GetMembers())
            {
                switch (member)
                {
                    case IFieldSymbol { IsRequired: true }:
                    case IPropertySymbol { IsRequired: true } property
                        when !IsBuildableProperty(property, builderSymbol, compilation):
                        return BuildSupport.None;
                }
            }
        }

        return BuildSupport.Generated;
    }

    private static ImmutableArray<BuilderPropertySpec> ExtractGetInitProperties(
        INamedTypeSymbol outerModelSymbol,
        INamedTypeSymbol builderSymbol,
        Compilation compilation,
        CancellationToken cancellationToken,
        out string snapshotFieldIdentifier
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

        snapshotFieldIdentifier = AllocateBackingFieldName("snapshot", reservedNames);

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
        if (!IsBuildableProperty(property, builderSymbol, compilation))
        {
            return null;
        }

        var isNonNullableReference =
            property.Type.IsReferenceType
            && property.Type.NullableAnnotation == NullableAnnotation.NotAnnotated;
        var requiredMessage = SymbolDisplay.FormatLiteral(
            $"{builderSymbol.ContainingType?.Name}.{property.Name} must be set before calling Build().",
            quote: true
        );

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

            var backingFieldName = AllocateBackingFieldName(camelName, reservedFieldNames);

            return BuilderPropertySpec.CreateSlotBacked(
                SlotKind.Object,
                accessibilityKeyword,
                propertyIdentifier,
                withMethodIdentifier,
                parameterIdentifier,
                slotSourceTypeName: nonNullableSourceType.ToDisplayString(TypeDisplayFormat),
                slotBuilderTypeName: nonNullableBuilderType.ToDisplayString(TypeDisplayFormat),
                slotBuilderTypeArguments: ImmutableArray<string>.Empty,
                sourceInputParameterTypeName: nullableSourceType.ToDisplayString(TypeDisplayFormat),
                emitSourceWithOverload: true,
                ImmutableArrayKind.None,
                promoteFunction: String.Empty,
                promoteComparerProperty: String.Empty,
                factoryCallee: String.Empty,
                factoryWrapperCallee: String.Empty,
                FactoryArguments.Items,
                factoryTypeArguments: ImmutableArray<string>.Empty,
                backingFieldIdentifier: EscapeIdentifierIfNeeded(backingFieldName),
                buildLocalIdentifier: FormatBuildLocalIdentifier(backingFieldName),
                isNonNullableReference ? NullHandling.Throw : NullHandling.Accept,
                requiredMessage
            );
        }

        if (
            TryCreateCollectionPropertySpec(
                property.Type,
                isNonNullableReference,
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

        // The builder widens every type that can hold null to its nullable form.
        NullHandling buildNullHandling;
        if (isNonNullableReference)
        {
            buildNullHandling = NullHandling.Throw;
        }
        else if (
            property.Type.IsValueType
            || property.Type.IsReferenceType
            || property.Type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer
        )
        {
            buildNullHandling = NullHandling.Accept;
        }
        else
        {
            buildNullHandling = NullHandling.Suppress;
        }

        return BuilderPropertySpec.CreateScalar(
            accessibilityKeyword,
            typeName: builderPropertyType.ToDisplayString(TypeDisplayFormat),
            propertyIdentifier,
            withMethodIdentifier,
            parameterIdentifier,
            buildNullHandling,
            requiredMessage,
            GetSetterChangeCheck(property.Type)
        );
    }

    // How a setter tells that it changes a property, for the built-in types, whose equality is
    // their value. Setting a property of any other type always counts as a change: Equals cannot
    // be trusted to mean that, as an entity that compares by identity would report that its next
    // version changes nothing.
    private static ChangeCheck GetSetterChangeCheck(ITypeSymbol type)
    {
        var isNullable = false;
        if (
            type is INamedTypeSymbol
            {
                OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
                TypeArguments.Length: 1
            } nullableType
        )
        {
            isNullable = true;
            type = nullableType.TypeArguments[0];
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            return ChangeCheck.Operator;
        }

        switch (type.SpecialType)
        {
            case SpecialType.System_Boolean:
            case SpecialType.System_Char:
            case SpecialType.System_SByte:
            case SpecialType.System_Byte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_IntPtr:
            case SpecialType.System_UIntPtr:
            case SpecialType.System_String:
                return ChangeCheck.Operator;

            // Compared by their bits: == holds for 0.0 and -0.0, and never for NaN.
            case SpecialType.System_Single:
                return isNullable ? ChangeCheck.NullableSingleBits : ChangeCheck.SingleBits;
            case SpecialType.System_Double:
                return isNullable ? ChangeCheck.NullableDoubleBits : ChangeCheck.DoubleBits;

            default:
                return ChangeCheck.Always;
        }
    }

    private static bool IsBuildableProperty(
        IPropertySymbol property,
        INamedTypeSymbol builderSymbol,
        Compilation compilation
    )
    {
        if (property.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal))
        {
            return false;
        }

        var getter = ResolveGetter(property);
        var setter = ResolveSetter(property);

        if (getter is null || setter is not { IsInitOnly: true })
        {
            return false;
        }

        return compilation.IsSymbolAccessibleWithin(getter, builderSymbol)
            && compilation.IsSymbolAccessibleWithin(setter, builderSymbol);
    }

    private static string FormatBuildLocalIdentifier(string backingFieldName)
    {
        // Backing field names are unique and start with an underscore, so the locals of the
        // generated Build method are unique too and never hide a field.
        return EscapeIdentifierIfNeeded(backingFieldName.TrimStart('_'));
    }

    private static BuilderPropertySpec? TryCreateCollectionPropertySpec(
        ITypeSymbol propertyType,
        bool isNonNullableReference,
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

        // The element type of a list or the value type of a dictionary, as the model declares it
        // and, when it has a builder of its own, as the pair of types its slots hold.
        var elementTypeName = collectionInfo.ElementOrValueType.ToDisplayString(TypeDisplayFormat);
        var elementSlotTypeNames = nestedElementBuilder is null
            ? ImmutableArray.Create(elementTypeName)
            : ImmutableArray.Create(
                collectionInfo
                    .ElementOrValueType.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                    .ToDisplayString(TypeDisplayFormat),
                nestedElementBuilder
                    .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                    .ToDisplayString(TypeDisplayFormat)
            );

        string slotSourceTypeName;
        string sourceInputParameterTypeName;
        if (collectionInfo.ImmutableArrayKind != ImmutableArrayKind.None)
        {
            slotSourceTypeName =
                $"global::System.Collections.Generic.IReadOnlyList<{elementTypeName}>";
            var immutableArrayDisplay =
                $"global::System.Collections.Immutable.ImmutableArray<{elementTypeName}>";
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

        SlotKind slotKind;
        string slotBuilderTypeName;
        ImmutableArray<string> slotBuilderTypeArguments;
        string promoteFunction;
        (string Wrapper, string Callee, FactoryArguments Arguments) factory;
        ImmutableArray<string> factoryTypeArguments;

        if (collectionInfo.Kind == CollectionKind.List)
        {
            slotKind = SlotKind.List;
            slotBuilderTypeName = ListBuilderQualifiedName;
            slotBuilderTypeArguments = elementSlotTypeNames;
            promoteFunction = nestedElementBuilder is null
                ? $"{BuilderCollectionsQualifiedName}.PromoteList"
                : $"{BuilderCollectionsQualifiedName}.PromoteBuildableList";
            factory = SelectListFactory(collectionInfo);
            factoryTypeArguments = ImmutableArray.Create(elementTypeName);
        }
        else
        {
            var keyTypeName = collectionInfo
                .KeyType!.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                .ToDisplayString(TypeDisplayFormat);

            slotKind = SlotKind.Dictionary;
            slotBuilderTypeName = DictionaryBuilderQualifiedName;
            slotBuilderTypeArguments = elementSlotTypeNames.Insert(0, keyTypeName);
            promoteFunction = nestedElementBuilder is null
                ? $"{BuilderCollectionsQualifiedName}.PromoteDictionary"
                : $"{BuilderCollectionsQualifiedName}.PromoteBuildableDictionary";
            factory = SelectDictionaryFactory(collectionInfo);
            factoryTypeArguments = ImmutableArray.Create(keyTypeName, elementTypeName);
        }

        // A collection of plain elements whose builder is the very type the model declares takes
        // that type through the overload for the builder.
        var emitSourceWithOverload =
            nestedElementBuilder is not null
            || !String.Equals(
                $"{slotBuilderTypeName}<{String.Join(", ", slotBuilderTypeArguments)}>?",
                sourceInputParameterTypeName,
                StringComparison.Ordinal
            );

        return BuilderPropertySpec.CreateSlotBacked(
            slotKind,
            accessibilityKeyword,
            propertyIdentifier,
            withMethodIdentifier,
            parameterIdentifier,
            slotSourceTypeName,
            slotBuilderTypeName,
            slotBuilderTypeArguments,
            sourceInputParameterTypeName,
            emitSourceWithOverload,
            collectionInfo.ImmutableArrayKind,
            promoteFunction,
            promoteComparerProperty: collectionInfo.DictionaryComparerPropertyName ?? String.Empty,
            factory.Callee,
            factory.Wrapper,
            factory.Arguments,
            factoryTypeArguments,
            backingFieldIdentifier,
            buildLocalIdentifier: FormatBuildLocalIdentifier(backingFieldIdentifier),
            isNonNullableReference && collectionInfo.ImmutableArrayKind == ImmutableArrayKind.None
                ? NullHandling.Empty
                : NullHandling.Accept,
            buildRequiredMessage: String.Empty
        );
    }

    // What turns the built elements, a fresh array the result may keep, into the collection type
    // the model declares: a constructor or factory method, sometimes inside a read-only wrapper.
    // No callee at all means that the array itself is the collection.
    private static (string Wrapper, string Callee, FactoryArguments Arguments) SelectListFactory(
        CollectionTypeInfo collectionInfo
    )
    {
        const string Generic = "global::System.Collections.Generic";
        const string ObjectModel = "global::System.Collections.ObjectModel";
        const string Immutable = "global::System.Collections.Immutable";

        var (wrapper, callee) = (collectionInfo.TypeNamespace, collectionInfo.TypeName) switch
        {
            ("System", "Array") => (String.Empty, String.Empty),
            ("System.Collections.Generic", "List" or "IList" or "ICollection") => (
                String.Empty,
                $"new {Generic}.List"
            ),
            ("System.Collections.Generic", "HashSet" or "ISet") => (
                String.Empty,
                $"new {Generic}.HashSet"
            ),
            ("System.Collections.Generic", "IReadOnlySet") => (
                $"new {ObjectModel}.ReadOnlySet",
                $"new {Generic}.HashSet"
            ),
            ("System.Collections.Generic", "SortedSet") => (
                String.Empty,
                $"new {Generic}.SortedSet"
            ),
            ("System.Collections.ObjectModel", "Collection") => (
                $"new {ObjectModel}.Collection",
                $"new {Generic}.List"
            ),
            ("System.Collections.ObjectModel", "ReadOnlyCollection") => (
                String.Empty,
                $"new {ObjectModel}.ReadOnlyCollection"
            ),
            ("System.Collections.Immutable", "ImmutableList" or "IImmutableList") => (
                String.Empty,
                $"{Immutable}.ImmutableList.CreateRange"
            ),
            ("System.Collections.Immutable", "ImmutableHashSet" or "IImmutableSet") => (
                String.Empty,
                $"{Immutable}.ImmutableHashSet.CreateRange"
            ),
            ("System.Collections.Immutable", "ImmutableSortedSet") => (
                String.Empty,
                $"{Immutable}.ImmutableSortedSet.CreateRange"
            ),
            ("System.Collections.Frozen", "FrozenSet") => (
                String.Empty,
                "global::System.Collections.Frozen.FrozenSet.ToFrozenSet"
            ),
            // ImmutableArray, and the read-only interfaces it implements: IReadOnlyList,
            // IReadOnlyCollection and IEnumerable. It wraps the array without copying it.
            _ => (
                String.Empty,
                "global::System.Runtime.InteropServices.ImmutableCollectionsMarshal.AsImmutableArray"
            ),
        };

        return (wrapper, callee, FactoryArguments.Items);
    }

    private static (
        string Wrapper,
        string Callee,
        FactoryArguments Arguments
    ) SelectDictionaryFactory(CollectionTypeInfo collectionInfo)
    {
        const string Generic = "global::System.Collections.Generic";
        const string Immutable = "global::System.Collections.Immutable";
        const string Dictionary = $"new {Generic}.Dictionary";

        return (collectionInfo.TypeNamespace, collectionInfo.TypeName) switch
        {
            ("System.Collections.Generic", "SortedDictionary") => (
                $"new {Generic}.SortedDictionary",
                Dictionary,
                FactoryArguments.ItemsThenComparer
            ),
            ("System.Collections.Generic", "SortedList") => (
                $"new {Generic}.SortedList",
                Dictionary,
                FactoryArguments.ItemsThenComparer
            ),
            ("System.Collections.Generic", "IReadOnlyDictionary")
            or ("System.Collections.ObjectModel", "ReadOnlyDictionary") => (
                "new global::System.Collections.ObjectModel.ReadOnlyDictionary",
                Dictionary,
                FactoryArguments.ItemsThenComparer
            ),
            ("System.Collections.Concurrent", "ConcurrentDictionary") => (
                String.Empty,
                "new global::System.Collections.Concurrent.ConcurrentDictionary",
                FactoryArguments.ItemsThenComparer
            ),
            ("System.Collections.Immutable", "ImmutableDictionary" or "IImmutableDictionary") => (
                String.Empty,
                $"{Immutable}.ImmutableDictionary.CreateRange",
                FactoryArguments.ComparerThenItems
            ),
            ("System.Collections.Immutable", "ImmutableSortedDictionary") => (
                String.Empty,
                $"{Immutable}.ImmutableSortedDictionary.CreateRange",
                FactoryArguments.Items
            ),
            ("System.Collections.Frozen", "FrozenDictionary") => (
                String.Empty,
                "global::System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary",
                FactoryArguments.ItemsThenComparer
            ),
            // Dictionary and IDictionary.
            _ => (String.Empty, Dictionary, FactoryArguments.ItemsThenComparer),
        };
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
                dictionaryComparerPropertyName: null,
                typeNamespace: "System",
                typeName: "Array"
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
                    dictionaryComparerPropertyName: null,
                    typeNamespace: "System.Collections.Immutable",
                    typeName: "ImmutableArray"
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
                    dictionaryComparerPropertyName: null,
                    typeNamespace: ns,
                    typeName: name
                );
            }

            if (IsKnownSingleElementCollectionType(ns, name))
            {
                return new CollectionTypeInfo(
                    CollectionKind.List,
                    keyType: null,
                    elementOrValueType: namedType.TypeArguments[0],
                    ImmutableArrayKind.None,
                    dictionaryComparerPropertyName: null,
                    typeNamespace: ns,
                    typeName: name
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
                dictionaryComparerPropertyName: comparerProp,
                typeNamespace: ns,
                typeName: name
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

            if (
                !ImplementsOrWillEmitEnterpriseBuilderInterface(
                    nestedType,
                    namedPropertyType,
                    compilation
                )
            )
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
        INamedTypeSymbol sourceModelSymbol,
        Compilation compilation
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

        if (
            ResolveBuildSupport(nestedBuilderSymbol, sourceModelSymbol, compilation)
            == BuildSupport.None
        )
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

    // Rendering writes at most one fully qualified name on a line, as that is what makes generated
    // code long: every type argument, parameter and argument that may hold one gets a line of its
    // own. Nothing is measured, so short names are broken up as well.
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

        for (var i = 0; i < spec.TypeHierarchy.Length; i++)
        {
            source.AppendLine($"partial class {spec.TypeHierarchy[i]}");
            if (i == spec.TypeHierarchy.Length - 1 && spec.EmitEnterpriseBuilderInterface)
            {
                using (source.EnterIndent())
                {
                    RenderBuilderInterface(source, spec, prefix: ": ", suffix: String.Empty);
                }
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
                RenderSlotBuilderType(source, prop, prefix: String.Empty, suffix: String.Empty);
            }

            source.AppendLine($"> {prop.BackingFieldIdentifier};");

            wroteAnyMember = true;
        }

        if (spec.EmitBuildMethod)
        {
            if (wroteAnyMember)
            {
                source.AppendLine();
            }

            source.AppendLine(
                "// The model this builder is known to equal as long as its nested builders are unchanged:"
            );
            source.AppendLine(
                "// the one it was created from, or the last one it built. Setting a property clears it."
            );
            source.AppendLine(
                $"private {spec.OuterModelTypeName}? {spec.SnapshotFieldIdentifier};"
            );

            wroteAnyMember = true;
        }

        if (spec.EmitParameterlessConstructor)
        {
            if (wroteAnyMember)
            {
                source.AppendLine();
            }

            source.AppendLine($"public {spec.BuilderConstructorName}() {{ }}");

            wroteAnyMember = true;
        }

        if (spec.EmitCopyConstructor)
        {
            if (wroteAnyMember)
            {
                source.AppendLine();
            }

            source.AppendLine($"public {spec.BuilderConstructorName}(");
            using (source.EnterIndent())
            {
                source.AppendLine($"{spec.OuterModelTypeName} source");
            }

            source.AppendLine(")");
            using (source.EnterBlock())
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
                            RenderSourceToSlotAssignment(
                                source,
                                prop,
                                $"source.{prop.PropertyIdentifier}"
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

                if (spec.EmitBuildMethod)
                {
                    source.AppendLine();
                    source.AppendLine($"{spec.SnapshotFieldIdentifier} = source;");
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
                    RenderScalarProperty(source, spec, prop);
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

        if (spec.EmitBuildMethod)
        {
            if (wroteAnyMember)
            {
                source.AppendLine();
            }

            RenderBuildMethod(source, spec);
            wroteAnyMember = true;
        }

        if (spec.EmitEnterpriseBuilderInterface)
        {
            if (wroteAnyMember)
            {
                source.AppendLine();
            }

            RenderBuilderInterface(
                source,
                spec,
                prefix: $"static {builderTypeHeader} ",
                suffix: ".Create()"
            );
            using (source.EnterBlock())
            {
                source.AppendLine($"return new {builderTypeHeader}();");
            }

            source.AppendLine();
            RenderBuilderInterface(
                source,
                spec,
                prefix: $"static {builderTypeHeader} ",
                suffix: ".Create("
            );
            using (source.EnterIndent())
            {
                source.AppendLine($"{spec.OuterModelTypeName} source");
            }

            source.AppendLine(")");
            using (source.EnterBlock())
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

    // Writes the interface the builder implements, between what comes before and after it.
    private static void RenderBuilderInterface(
        CSharpSourceBuilder source,
        BuilderSpec spec,
        string prefix,
        string suffix
    )
    {
        source.AppendLine($"{prefix}{EnterpriseBuilderInterfaceQualifiedName}<");
        using (source.EnterIndent())
        {
            source.AppendLine($"{spec.OuterModelTypeName},");
            source.AppendLine(spec.BuilderFullTypeName);
        }

        source.AppendLine($">{suffix}");
    }

    // Writes the type of the builder a slot holds, between what comes before and after it.
    private static void RenderSlotBuilderType(
        CSharpSourceBuilder source,
        BuilderPropertySpec prop,
        string prefix,
        string suffix
    )
    {
        if (prop.SlotBuilderTypeArguments.IsEmpty)
        {
            source.AppendLine($"{prefix}{prop.SlotBuilderTypeName}{suffix}");
            return;
        }

        source.AppendLine($"{prefix}{prop.SlotBuilderTypeName}<");
        RenderTypeArguments(source, prop.SlotBuilderTypeArguments);
        source.AppendLine($">{suffix}");
    }

    private static void RenderTypeArguments(
        CSharpSourceBuilder source,
        ImmutableArray<string> typeArguments
    )
    {
        using (source.EnterIndent())
        {
            for (var i = 0; i < typeArguments.Length; i++)
            {
                source.Append(typeArguments[i]);
                source.AppendLine(i < typeArguments.Length - 1 ? "," : String.Empty);
            }
        }
    }

    // Writes the lambda that makes the builder of a collection slot from the model's collection.
    private static void RenderPromoteLambda(CSharpSourceBuilder source, BuilderPropertySpec prop)
    {
        source.AppendLine("static source =>");
        using (source.EnterIndent())
        {
            source.AppendLine($"{prop.PromoteFunction}<");
            RenderTypeArguments(source, prop.SlotBuilderTypeArguments);
            if (String.IsNullOrEmpty(prop.PromoteComparerProperty))
            {
                source.AppendLine(">(source)");
            }
            else
            {
                source.AppendLine($">(source, source.{prop.PromoteComparerProperty})");
            }
        }
    }

    // Assigns a value of the model to the slot that holds it. An ImmutableArray is a struct, so it
    // is held as the list it implements, and its default value as no list at all.
    private static void RenderSourceToSlotAssignment(
        CSharpSourceBuilder source,
        BuilderPropertySpec prop,
        string value
    )
    {
        switch (prop.ImmutableArrayKind)
        {
            case ImmutableArrayKind.ValueType:
                source.AppendLine($"{prop.BackingFieldIdentifier} = {value}.IsDefault");
                using (source.EnterIndent())
                {
                    source.AppendLine("? null");
                    source.AppendLine($": ({prop.SlotSourceTypeName})");
                    using (source.EnterIndent())
                    {
                        source.AppendLine($"{value};");
                    }
                }

                break;

            case ImmutableArrayKind.NullableValueType:
                source.AppendLine($"{prop.BackingFieldIdentifier} =");
                using (source.EnterIndent())
                {
                    source.AppendLine($"{value}.HasValue");
                    source.AppendLine($"&& !{value}.Value.IsDefault");
                    using (source.EnterIndent())
                    {
                        source.AppendLine($"? ({prop.SlotSourceTypeName})");
                        using (source.EnterIndent())
                        {
                            source.AppendLine($"{value}.Value");
                        }

                        source.AppendLine(": null;");
                    }
                }

                break;

            default:
                source.AppendLine($"{prop.BackingFieldIdentifier} = {value};");
                break;
        }
    }

    private static void RenderBuildMethod(CSharpSourceBuilder source, BuilderSpec spec)
    {
        var snapshot = spec.SnapshotFieldIdentifier;

        using (source.EnterBlock($"public {spec.OuterModelTypeName} {BuildMethodName}()"))
        {
            var slotCount = 0;
            foreach (var prop in spec.Properties)
            {
                if (prop.IsSlotBacked)
                {
                    slotCount++;
                    RenderBuildLocal(source, prop);
                }
            }

            if (slotCount > 0)
            {
                source.AppendLine();
            }

            // Nothing was set since the snapshot, and every nested builder built what it holds.
            if (slotCount == 0)
            {
                source.AppendLine($"if ({snapshot} is not null)");
            }
            else
            {
                source.AppendLine("if (");
                using (source.EnterIndent())
                {
                    source.AppendLine($"{snapshot} is not null");
                    foreach (var prop in spec.Properties)
                    {
                        if (!prop.IsSlotBacked)
                        {
                            continue;
                        }

                        if (prop.ImmutableArrayKind != ImmutableArrayKind.None)
                        {
                            source.AppendLine(
                                $"&& {prop.BuildLocalIdentifier} == {snapshot}.{prop.PropertyIdentifier}"
                            );
                            continue;
                        }

                        source.AppendLine("&& global::System.Object.ReferenceEquals(");
                        using (source.EnterIndent())
                        {
                            source.AppendLine($"{prop.BuildLocalIdentifier},");
                            source.AppendLine($"{snapshot}.{prop.PropertyIdentifier}");
                        }

                        source.AppendLine(")");
                    }
                }

                source.AppendLine(")");
            }

            using (source.EnterBlock())
            {
                source.AppendLine($"return {snapshot};");
            }

            source.AppendLine();
            source.AppendLine($"{snapshot} =");
            using (source.EnterIndent())
            {
                source.AppendLine($"new {spec.OuterModelTypeName}");
                source.OpenBrace();
                foreach (var prop in spec.Properties)
                {
                    RenderBuildInitializer(source, prop);
                }

                source.CloseBrace(";");
            }

            source.AppendLine($"return {snapshot};");
        }
    }

    // Declares the local that holds what a slot built.
    private static void RenderBuildLocal(CSharpSourceBuilder source, BuilderPropertySpec prop)
    {
        // An ImmutableArray is held as the list it implements, and built as one.
        var unwrap = prop.ImmutableArrayKind switch
        {
            ImmutableArrayKind.ValueType => "ToImmutableArray",
            ImmutableArrayKind.NullableValueType => "ToNullableImmutableArray",
            _ => null,
        };
        var build = prop.BuildNullHandling == NullHandling.Empty ? "BuildOrEmpty" : "Build";

        source.AppendLine($"var {prop.BuildLocalIdentifier} =");
        source.Indent();

        if (unwrap is not null)
        {
            source.AppendLine($"{BuilderCollectionsQualifiedName}.{unwrap}(");
            source.Indent();
        }

        source.AppendLine($"{BuilderSlotQualifiedName}.{build}(");
        using (source.EnterIndent())
        {
            if (prop.SlotKind == SlotKind.Object)
            {
                source.AppendLine(prop.BackingFieldIdentifier);
            }
            else
            {
                source.AppendLine($"{prop.BackingFieldIdentifier},");
                RenderFactoryLambda(source, prop);
            }
        }

        if (unwrap is not null)
        {
            source.AppendLine(")");
            source.Unindent();
        }

        source.AppendLine(");");
        source.Unindent();
    }

    // Writes the lambda that creates the model's collection from its built elements.
    private static void RenderFactoryLambda(CSharpSourceBuilder source, BuilderPropertySpec prop)
    {
        source.AppendLine(
            prop.SlotKind == SlotKind.Dictionary ? "static (items, comparer) =>" : "static items =>"
        );

        using (source.EnterIndent())
        {
            if (String.IsNullOrEmpty(prop.FactoryCallee))
            {
                source.AppendLine("items");
                return;
            }

            var hasWrapper = !String.IsNullOrEmpty(prop.FactoryWrapperCallee);
            if (hasWrapper)
            {
                source.AppendLine($"{prop.FactoryWrapperCallee}<");
                RenderTypeArguments(source, prop.FactoryTypeArguments);
                source.AppendLine(">(");
                source.Indent();
            }

            source.AppendLine($"{prop.FactoryCallee}<");
            RenderTypeArguments(source, prop.FactoryTypeArguments);
            source.AppendLine(
                prop.FactoryArguments switch
                {
                    FactoryArguments.ItemsThenComparer => ">(items, comparer)",
                    FactoryArguments.ComparerThenItems => ">(comparer, items)",
                    _ => ">(items)",
                }
            );

            if (hasWrapper)
            {
                source.Unindent();
                source.AppendLine(")");
            }
        }
    }

    // Sets a property of the model that Build creates.
    private static void RenderBuildInitializer(CSharpSourceBuilder source, BuilderPropertySpec prop)
    {
        var value = prop.IsSlotBacked
            ? prop.BuildLocalIdentifier
            : $"this.{prop.PropertyIdentifier}";

        switch (prop.BuildNullHandling)
        {
            case NullHandling.Throw:
                source.AppendLine($"{prop.PropertyIdentifier} = {value}");
                using (source.EnterIndent())
                {
                    source.AppendLine("?? throw new global::System.InvalidOperationException(");
                    using (source.EnterIndent())
                    {
                        source.AppendLine(prop.BuildRequiredMessage);
                    }

                    source.AppendLine("),");
                }

                break;

            case NullHandling.Suppress:
                source.AppendLine($"{prop.PropertyIdentifier} = {value}!,");
                break;

            default:
                source.AppendLine($"{prop.PropertyIdentifier} = {value},");
                break;
        }
    }

    private static void RenderScalarProperty(
        CSharpSourceBuilder source,
        BuilderSpec spec,
        BuilderPropertySpec prop
    )
    {
        if (!spec.EmitBuildMethod)
        {
            source.AppendLine(
                $$"""{{prop.AccessibilityKeyword}} {{prop.TypeName}} {{prop.PropertyIdentifier}} { get; set; }"""
            );
            return;
        }

        using (
            source.EnterBlock(
                $"{prop.AccessibilityKeyword} {prop.TypeName} {prop.PropertyIdentifier}"
            )
        )
        {
            source.AppendLine("get;");
            using (source.EnterBlock("set"))
            {
                if (prop.SetterChangeCheck == ChangeCheck.Always)
                {
                    source.AppendLine("field = value;");
                    source.AppendLine($"{spec.SnapshotFieldIdentifier} = null;");
                    return;
                }

                RenderSetterChangeCondition(source, prop.SetterChangeCheck);
                using (source.EnterBlock())
                {
                    source.AppendLine("field = value;");
                    source.AppendLine($"{spec.SnapshotFieldIdentifier} = null;");
                }
            }
        }
    }

    private static void RenderSetterChangeCondition(CSharpSourceBuilder source, ChangeCheck check)
    {
        if (check == ChangeCheck.Operator)
        {
            source.AppendLine("if (field != value)");
            return;
        }

        var (toBits, zero) = check is ChangeCheck.SingleBits or ChangeCheck.NullableSingleBits
            ? ("global::System.BitConverter.SingleToInt32Bits", "0f")
            : ("global::System.BitConverter.DoubleToInt64Bits", "0d");

        source.AppendLine("if (");
        using (source.EnterIndent())
        {
            if (check is ChangeCheck.SingleBits or ChangeCheck.DoubleBits)
            {
                source.AppendLine($"{toBits}(field)");
                source.AppendLine($"!= {toBits}(value)");
            }
            else
            {
                source.AppendLine("field.HasValue != value.HasValue");
                source.AppendLine($"|| {toBits}(field ?? {zero})");
                using (source.EnterIndent())
                {
                    source.AppendLine($"!= {toBits}(value ?? {zero})");
                }
            }
        }

        source.AppendLine(")");
    }

    private static void RenderSlotBackedProperty(
        CSharpSourceBuilder source,
        BuilderPropertySpec prop
    )
    {
        RenderSlotBuilderType(
            source,
            prop,
            prefix: $"{prop.AccessibilityKeyword} ",
            suffix: $"? {prop.PropertyIdentifier}"
        );
        using (source.EnterBlock())
        {
            source.AppendLine("get =>");
            using (source.EnterIndent())
            {
                source.AppendLine($"{BuilderSlotQualifiedName}.GetOrPromote(");
                using (source.EnterIndent())
                {
                    if (prop.SlotKind == SlotKind.Object)
                    {
                        source.AppendLine($"ref {prop.BackingFieldIdentifier}");
                    }
                    else
                    {
                        source.AppendLine($"ref {prop.BackingFieldIdentifier},");
                        RenderPromoteLambda(source, prop);
                    }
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
        source.AppendLine(
            $"{prop.AccessibilityKeyword} {builderTypeHeader} {prop.WithMethodIdentifier}("
        );
        using (source.EnterIndent())
        {
            source.AppendLine($"{prop.TypeName} {prop.ParameterIdentifier}");
        }

        source.AppendLine(")");
        using (source.EnterBlock())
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
        source.AppendLine(
            $"{prop.AccessibilityKeyword} {builderTypeHeader} {prop.WithMethodIdentifier}("
        );
        using (source.EnterIndent())
        {
            RenderSlotBuilderType(
                source,
                prop,
                prefix: String.Empty,
                suffix: $"? {prop.ParameterIdentifier}"
            );
        }

        source.AppendLine(")");
        using (source.EnterBlock())
        {
            source.AppendLine($"{prop.BackingFieldIdentifier} = {prop.ParameterIdentifier};");
            source.AppendLine("return this;");
        }

        // 2. WithProp(TSource? prop) - stores source value directly in CoW slot
        if (prop.EmitSourceWithOverload)
        {
            source.AppendLine();
            source.AppendLine(
                $"{prop.AccessibilityKeyword} {builderTypeHeader} {prop.WithMethodIdentifier}("
            );
            using (source.EnterIndent())
            {
                source.AppendLine(
                    $"{prop.SourceInputParameterTypeName} {prop.ParameterIdentifier}"
                );
            }

            source.AppendLine(")");
            using (source.EnterBlock())
            {
                RenderSourceToSlotAssignment(source, prop, prop.ParameterIdentifier);
                source.AppendLine("return this;");
            }
        }

        // 3. WithProp(Action<TSlotBuilder> configure) - auto-instantiates or promotes CoW slot
        source.AppendLine();
        source.AppendLine(
            $"{prop.AccessibilityKeyword} {builderTypeHeader} {prop.WithMethodIdentifier}("
        );
        using (source.EnterIndent())
        {
            RenderSlotBuilderType(
                source,
                prop,
                prefix: "global::System.Action<",
                suffix: "> configure"
            );
        }

        source.AppendLine(")");
        using (source.EnterBlock())
        {
            using (source.EnterBlock("if (configure is null)"))
            {
                source.AppendLine(
                    "throw new global::System.ArgumentNullException(nameof(configure));"
                );
            }

            source.AppendLine();
            source.AppendLine("configure(");
            using (source.EnterIndent())
            {
                source.AppendLine($"{BuilderSlotQualifiedName}.GetOrInitialize(");
                using (source.EnterIndent())
                {
                    if (prop.SlotKind == SlotKind.Object)
                    {
                        source.AppendLine($"ref {prop.BackingFieldIdentifier}");
                    }
                    else
                    {
                        source.AppendLine($"ref {prop.BackingFieldIdentifier},");
                        source.AppendLine("static () =>");
                        using (source.EnterIndent())
                        {
                            RenderSlotBuilderType(source, prop, prefix: "new ", suffix: "(),");
                        }

                        RenderPromoteLambda(source, prop);
                    }
                }

                source.AppendLine(")");
            }

            source.AppendLine(");");
            source.AppendLine("return this;");
        }
    }

    private enum BuildSupport
    {
        None,
        Generated,
        Declared,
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
        string? dictionaryComparerPropertyName,
        string typeNamespace,
        string typeName
    )
    {
        public string TypeNamespace { get; } = typeNamespace;
        public string TypeName { get; } = typeName;
        public CollectionKind Kind { get; } = kind;
        public ITypeSymbol? KeyType { get; } = keyType;
        public ITypeSymbol ElementOrValueType { get; } = elementOrValueType;
        public ImmutableArrayKind ImmutableArrayKind { get; } = immutableArrayKind;
        public string? DictionaryComparerPropertyName { get; } = dictionaryComparerPropertyName;
    }

    private enum SlotKind
    {
        // Not a slot: the builder holds the value itself.
        Scalar,

        // A model that has a builder of its own.
        Object,
        List,
        Dictionary,
    }

    // The arguments of the call that creates a collection from its built elements.
    private enum FactoryArguments
    {
        Items,
        ItemsThenComparer,
        ComparerThenItems,
    }

    // What Build does with a null where the model declares a property.
    private enum NullHandling
    {
        Accept,

        // The type is one the compiler cannot tell to be non-nullable, such as a type parameter.
        Suppress,
        Throw,

        // A collection, which is built empty.
        Empty,
    }

    // How a setter tells whether it changes the property.
    private enum ChangeCheck
    {
        Always,
        Operator,
        SingleBits,
        DoubleBits,
        NullableSingleBits,
        NullableDoubleBits,
    }

    // Names are kept in the pieces the generator composes them from, so that it can write each
    // piece on a line of its own: a fully qualified name is what makes a generated line long.
    private readonly struct BuilderPropertySpec(
        SlotKind slotKind,
        string accessibilityKeyword,
        string typeName,
        string propertyIdentifier,
        string withMethodIdentifier,
        string parameterIdentifier,
        string slotSourceTypeName,
        string slotBuilderTypeName,
        ImmutableArray<string> slotBuilderTypeArguments,
        string sourceInputParameterTypeName,
        bool emitSourceWithOverload,
        ImmutableArrayKind immutableArrayKind,
        string promoteFunction,
        string promoteComparerProperty,
        string factoryCallee,
        string factoryWrapperCallee,
        FactoryArguments factoryArguments,
        ImmutableArray<string> factoryTypeArguments,
        string backingFieldIdentifier,
        string buildLocalIdentifier,
        NullHandling buildNullHandling,
        string buildRequiredMessage,
        ChangeCheck setterChangeCheck
    ) : IEquatable<BuilderPropertySpec>
    {
        public SlotKind SlotKind { get; } = slotKind;
        public string AccessibilityKeyword { get; } = accessibilityKeyword;

        // The type of the builder's property, for a scalar.
        public string TypeName { get; } = typeName;
        public string PropertyIdentifier { get; } = propertyIdentifier;
        public string WithMethodIdentifier { get; } = withMethodIdentifier;
        public string ParameterIdentifier { get; } = parameterIdentifier;
        public string SlotSourceTypeName { get; } = slotSourceTypeName;

        // The builder a slot holds: its whole name for a model, and for a collection its name
        // without the type arguments, which follow.
        public string SlotBuilderTypeName { get; } = slotBuilderTypeName;
        public ImmutableArray<string> SlotBuilderTypeArguments { get; } = slotBuilderTypeArguments;
        public string SourceInputParameterTypeName { get; } = sourceInputParameterTypeName;
        public bool EmitSourceWithOverload { get; } = emitSourceWithOverload;
        public ImmutableArrayKind ImmutableArrayKind { get; } = immutableArrayKind;

        // For a collection, the function that makes its builder from the model's collection. It
        // takes the type arguments of the builder, and the comparer of a dictionary that has one.
        public string PromoteFunction { get; } = promoteFunction;
        public string PromoteComparerProperty { get; } = promoteComparerProperty;

        // For a collection, what creates it from its built elements: see SelectListFactory.
        public string FactoryCallee { get; } = factoryCallee;
        public string FactoryWrapperCallee { get; } = factoryWrapperCallee;
        public FactoryArguments FactoryArguments { get; } = factoryArguments;
        public ImmutableArray<string> FactoryTypeArguments { get; } = factoryTypeArguments;
        public string BackingFieldIdentifier { get; } = backingFieldIdentifier;

        // The local of the generated Build method that holds what the slot built.
        public string BuildLocalIdentifier { get; } = buildLocalIdentifier;
        public NullHandling BuildNullHandling { get; } = buildNullHandling;

        // The message, as a string literal, of the exception for a required property left null.
        public string BuildRequiredMessage { get; } = buildRequiredMessage;
        public ChangeCheck SetterChangeCheck { get; } = setterChangeCheck;

        public bool IsSlotBacked
        {
            get { return SlotKind != SlotKind.Scalar; }
        }

        public static BuilderPropertySpec CreateScalar(
            string accessibilityKeyword,
            string typeName,
            string propertyIdentifier,
            string withMethodIdentifier,
            string parameterIdentifier,
            NullHandling buildNullHandling,
            string buildRequiredMessage,
            ChangeCheck setterChangeCheck
        )
        {
            return new BuilderPropertySpec(
                SlotKind.Scalar,
                accessibilityKeyword,
                typeName,
                propertyIdentifier,
                withMethodIdentifier,
                parameterIdentifier,
                slotSourceTypeName: String.Empty,
                slotBuilderTypeName: String.Empty,
                slotBuilderTypeArguments: ImmutableArray<string>.Empty,
                sourceInputParameterTypeName: String.Empty,
                emitSourceWithOverload: false,
                ImmutableArrayKind.None,
                promoteFunction: String.Empty,
                promoteComparerProperty: String.Empty,
                factoryCallee: String.Empty,
                factoryWrapperCallee: String.Empty,
                FactoryArguments.Items,
                factoryTypeArguments: ImmutableArray<string>.Empty,
                backingFieldIdentifier: String.Empty,
                buildLocalIdentifier: String.Empty,
                buildNullHandling,
                buildRequiredMessage,
                setterChangeCheck
            );
        }

        public static BuilderPropertySpec CreateSlotBacked(
            SlotKind slotKind,
            string accessibilityKeyword,
            string propertyIdentifier,
            string withMethodIdentifier,
            string parameterIdentifier,
            string slotSourceTypeName,
            string slotBuilderTypeName,
            ImmutableArray<string> slotBuilderTypeArguments,
            string sourceInputParameterTypeName,
            bool emitSourceWithOverload,
            ImmutableArrayKind immutableArrayKind,
            string promoteFunction,
            string promoteComparerProperty,
            string factoryCallee,
            string factoryWrapperCallee,
            FactoryArguments factoryArguments,
            ImmutableArray<string> factoryTypeArguments,
            string backingFieldIdentifier,
            string buildLocalIdentifier,
            NullHandling buildNullHandling,
            string buildRequiredMessage
        )
        {
            return new BuilderPropertySpec(
                slotKind,
                accessibilityKeyword,
                typeName: String.Empty,
                propertyIdentifier,
                withMethodIdentifier,
                parameterIdentifier,
                slotSourceTypeName,
                slotBuilderTypeName,
                slotBuilderTypeArguments,
                sourceInputParameterTypeName,
                emitSourceWithOverload,
                immutableArrayKind,
                promoteFunction,
                promoteComparerProperty,
                factoryCallee,
                factoryWrapperCallee,
                factoryArguments,
                factoryTypeArguments,
                backingFieldIdentifier,
                buildLocalIdentifier,
                buildNullHandling,
                buildRequiredMessage,
                ChangeCheck.Always
            );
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
                && String.Equals(
                    BackingFieldIdentifier,
                    other.BackingFieldIdentifier,
                    StringComparison.Ordinal
                )
                && String.Equals(
                    BuildLocalIdentifier,
                    other.BuildLocalIdentifier,
                    StringComparison.Ordinal
                )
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
            hashCode.Add(PropertyIdentifier, StringComparer.Ordinal);
            hashCode.Add(WithMethodIdentifier, StringComparer.Ordinal);
            hashCode.Add(ParameterIdentifier, StringComparer.Ordinal);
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

            hashCode.Add(BackingFieldIdentifier, StringComparer.Ordinal);
            hashCode.Add(BuildLocalIdentifier, StringComparer.Ordinal);
            hashCode.Add((int)BuildNullHandling);
            hashCode.Add(BuildRequiredMessage, StringComparer.Ordinal);
            hashCode.Add((int)SetterChangeCheck);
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
        bool emitBuildMethod,
        string snapshotFieldIdentifier,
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
        public bool EmitBuildMethod { get; } = emitBuildMethod;

        // The field that holds the model the builder is known to equal, when it emits Build.
        public string SnapshotFieldIdentifier { get; } = snapshotFieldIdentifier;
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
                && EmitBuildMethod == other.EmitBuildMethod
                && String.Equals(
                    SnapshotFieldIdentifier,
                    other.SnapshotFieldIdentifier,
                    StringComparison.Ordinal
                )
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
            hashCode.Add(EmitBuildMethod);
            hashCode.Add(SnapshotFieldIdentifier, StringComparer.Ordinal);
            foreach (var property in Properties)
            {
                hashCode.Add(property);
            }
            hashCode.Add(HintName, StringComparer.Ordinal);
            return hashCode.ToHashCode();
        }
    }
}
