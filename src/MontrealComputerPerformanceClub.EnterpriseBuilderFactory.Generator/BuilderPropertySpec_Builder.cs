using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

partial class BuilderPropertySpec
{
    public sealed class Builder(
        IPropertySymbol propertySymbol,
        INamedTypeSymbol builderSymbol,
        FieldNameSet reservedFieldNames,
        Compilation compilation
    )
    {
        public bool TryBuild(
            CancellationToken ct,
            [MaybeNullWhen(false)] out BuilderPropertySpec spec
        )
        {
            if (
                propertySymbol.IsStatic
                || propertySymbol.IsIndexer
                || !propertySymbol.ExplicitInterfaceImplementations.IsEmpty
            )
            {
                spec = null;
                return false;
            }

            if (!BuildSupport.IsBuildableProperty(propertySymbol, builderSymbol, compilation))
            {
                spec = null;
                return false;
            }

            var isNonNullableReference =
                propertySymbol.Type is
                { IsReferenceType: true, NullableAnnotation: NullableAnnotation.NotAnnotated };
            var requiredMessage = SymbolDisplay.FormatLiteral(
                $"{builderSymbol.ContainingType?.Name}.{propertySymbol.Name} must be set before calling Build().",
                quote: true
            );

            var accessibilityKeyword =
                propertySymbol.DeclaredAccessibility == Accessibility.Internal
                    ? "internal"
                    : "public";

            var propertyIdentifier = new Identifier(propertySymbol.Name);
            var withMethodIdentifier = new Identifier($"With{propertySymbol.Name}");
            var camelName = ToCamelCase(propertySymbol.Name);
            var parameterIdentifier = new Identifier(camelName);

            if (
                TryFindNestedBuilderType(propertySymbol.Type, builderSymbol, ct) is
                { } nestedBuilderSymbol
            )
            {
                var nonNullableSourceType = propertySymbol.Type.WithNullableAnnotation(
                    NullableAnnotation.NotAnnotated
                );
                var nullableSourceType = propertySymbol.Type.WithNullableAnnotation(
                    NullableAnnotation.Annotated
                );
                var nonNullableBuilderType = nestedBuilderSymbol.WithNullableAnnotation(
                    NullableAnnotation.NotAnnotated
                );

                var backingFieldName = reservedFieldNames.Allocate(camelName);

                spec = new BuilderPropertySpec
                {
                    SlotKind = SlotKind.Object,
                    AccessibilityKeyword = accessibilityKeyword,
                    PropertyIdentifier = propertyIdentifier,
                    WithMethodIdentifier = withMethodIdentifier,
                    ParameterIdentifier = parameterIdentifier,
                    SlotSourceTypeName = nonNullableSourceType.ToDisplayString(
                        Constants.TypeDisplayFormat
                    ),
                    SlotBuilderTypeName = nonNullableBuilderType.ToDisplayString(
                        Constants.TypeDisplayFormat
                    ),
                    SourceInputParameterTypeName = nullableSourceType.ToDisplayString(
                        Constants.TypeDisplayFormat
                    ),
                    EmitSourceWithOverload = true,
                    BackingFieldIdentifier = backingFieldName,
                    BuildLocalIdentifier = FormatBuildLocalIdentifier(backingFieldName.Name),
                    BuildNullHandling = isNonNullableReference
                        ? NullHandling.Throw
                        : NullHandling.Accept,
                    BuildRequiredMessage = requiredMessage,
                };
                return true;
            }

            if (
                TryCreateCollectionPropertySpec(
                    propertySymbol.Type,
                    isNonNullableReference,
                    accessibilityKeyword,
                    camelName,
                    propertyIdentifier,
                    withMethodIdentifier,
                    parameterIdentifier,
                    reservedFieldNames,
                    ct
                ) is
                { } collectionSpec
            )
            {
                spec = collectionSpec;
                return true;
            }

            var builderPropertyType =
                propertySymbol.Type.IsValueType
                || propertySymbol.Type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer
                    ? propertySymbol.Type
                    : propertySymbol.Type.WithNullableAnnotation(NullableAnnotation.Annotated);

            // The builder widens every type that can hold null to its nullable form.
            NullHandling buildNullHandling;
            if (isNonNullableReference)
            {
                buildNullHandling = NullHandling.Throw;
            }
            else if (
                propertySymbol.Type.IsValueType
                || propertySymbol.Type.IsReferenceType
                || propertySymbol.Type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer
            )
            {
                buildNullHandling = NullHandling.Accept;
            }
            else
            {
                buildNullHandling = NullHandling.Suppress;
            }

            spec = new BuilderPropertySpec
            {
                SlotKind = SlotKind.Scalar,
                AccessibilityKeyword = accessibilityKeyword,
                TypeName = builderPropertyType.ToDisplayString(Constants.TypeDisplayFormat),
                PropertyIdentifier = propertyIdentifier,
                WithMethodIdentifier = withMethodIdentifier,
                ParameterIdentifier = parameterIdentifier,
                BuildNullHandling = buildNullHandling,
                BuildRequiredMessage = requiredMessage,
                SetterChangeCheck = GetSetterChangeCheck(propertySymbol.Type),
            };
            return true;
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

        private BuilderPropertySpec? TryCreateCollectionPropertySpec(
            ITypeSymbol propertyType,
            bool isNonNullableReference,
            string accessibilityKeyword,
            string camelName,
            Identifier propertyIdentifier,
            Identifier withMethodIdentifier,
            Identifier parameterIdentifier,
            FieldNameSet fieldNameSet,
            CancellationToken cancellationToken
        )
        {
            if (TryClassifyCollectionType(propertyType) is not { } collectionInfo)
            {
                return null;
            }

            var backingFieldIdentifier = fieldNameSet.Allocate(camelName);

            var nestedElementBuilder = TryFindNestedBuilderType(
                collectionInfo.ElementOrValueType,
                builderSymbol,
                cancellationToken
            );

            // The element type of a list or the value type of a dictionary, as the model declares it
            // and, when it has a builder of its own, as the pair of types its slots hold.
            var elementTypeName = collectionInfo.ElementOrValueType.ToDisplayString(
                Constants.TypeDisplayFormat
            );
            var elementSlotTypeNames = nestedElementBuilder is null
                ? ImmutableArray.Create(elementTypeName)
                : ImmutableArray.Create(
                    collectionInfo
                        .ElementOrValueType.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                        .ToDisplayString(Constants.TypeDisplayFormat),
                    nestedElementBuilder
                        .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                        .ToDisplayString(Constants.TypeDisplayFormat)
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
                    .ToDisplayString(Constants.TypeDisplayFormat);
                sourceInputParameterTypeName = propertyType
                    .WithNullableAnnotation(NullableAnnotation.Annotated)
                    .ToDisplayString(Constants.TypeDisplayFormat);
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
                slotBuilderTypeName = Constants.ListBuilderQualifiedName;
                slotBuilderTypeArguments = elementSlotTypeNames;
                promoteFunction = nestedElementBuilder is null
                    ? $"{Constants.BuilderCollectionsQualifiedName}.PromoteList"
                    : $"{Constants.BuilderCollectionsQualifiedName}.PromoteBuildableList";
                factory = SelectListFactory(collectionInfo);
                factoryTypeArguments = [elementTypeName];
            }
            else
            {
                var keyTypeName = collectionInfo
                    .KeyType!.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                    .ToDisplayString(Constants.TypeDisplayFormat);

                slotKind = SlotKind.Dictionary;
                slotBuilderTypeName = Constants.DictionaryBuilderQualifiedName;
                slotBuilderTypeArguments = elementSlotTypeNames.Insert(0, keyTypeName);
                promoteFunction = nestedElementBuilder is null
                    ? $"{Constants.BuilderCollectionsQualifiedName}.PromoteDictionary"
                    : $"{Constants.BuilderCollectionsQualifiedName}.PromoteBuildableDictionary";
                factory = SelectDictionaryFactory(collectionInfo);
                factoryTypeArguments = [keyTypeName, elementTypeName];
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

            return new BuilderPropertySpec
            {
                SlotKind = slotKind,
                AccessibilityKeyword = accessibilityKeyword,
                PropertyIdentifier = propertyIdentifier,
                WithMethodIdentifier = withMethodIdentifier,
                ParameterIdentifier = parameterIdentifier,
                SlotSourceTypeName = slotSourceTypeName,
                SlotBuilderTypeName = slotBuilderTypeName,
                SlotBuilderTypeArguments = slotBuilderTypeArguments,
                SourceInputParameterTypeName = sourceInputParameterTypeName,
                EmitSourceWithOverload = emitSourceWithOverload,
                ImmutableArrayKind = collectionInfo.ImmutableArrayKind,
                PromoteFunction = promoteFunction,
                PromoteComparerProperty = collectionInfo.DictionaryComparerPropertyName
                    ?? String.Empty,
                FactoryCallee = factory.Callee,
                FactoryWrapperCallee = factory.Wrapper,
                FactoryArguments = factory.Arguments,
                FactoryTypeArguments = factoryTypeArguments,
                BackingFieldIdentifier = backingFieldIdentifier,
                BuildLocalIdentifier = FormatBuildLocalIdentifier(backingFieldIdentifier.Name),
                BuildNullHandling =
                    isNonNullableReference
                    && collectionInfo.ImmutableArrayKind == ImmutableArrayKind.None
                        ? NullHandling.Empty
                        : NullHandling.Accept,
            };
        }

        private INamedTypeSymbol? TryFindNestedBuilderType(
            ITypeSymbol propertyType,
            INamedTypeSymbol currentBuilderSymbol,
            CancellationToken ct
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

                if (!IsValidBuilderTargetHierarchy(nestedType, ct))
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
                    && String.Equals(
                        attrClass.Name,
                        Constants.AttributeName,
                        StringComparison.Ordinal
                    )
                    && !attrClass.ContainingNamespace.IsGlobalNamespace
                    && String.Equals(
                        attrClass.ContainingNamespace.ToDisplayString(),
                        Constants.AttributeNamespace,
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
            CancellationToken ct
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
                    || !Symbols.AllDeclarationsArePartialClasses(current, ct)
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
                            Constants.EnterpriseBuilderInterfaceName,
                            StringComparison.Ordinal
                        )
                        && !iface.ContainingNamespace.IsGlobalNamespace
                        && String.Equals(
                            iface.ContainingNamespace.ToDisplayString(),
                            Constants.InfrastructureNamespace,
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
                BuildSupport.Resolve(nestedBuilderSymbol, sourceModelSymbol, compilation)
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
                    || arrayType.ElementType.TypeKind
                        is TypeKind.Pointer
                            or TypeKind.FunctionPointer
                )
                {
                    return null;
                }

                return new CollectionTypeInfo
                {
                    Kind = CollectionKind.List,
                    ElementOrValueType = arrayType.ElementType,
                    TypeNamespace = "System",
                    TypeName = "Array",
                };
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
                    return new CollectionTypeInfo
                    {
                        Kind = CollectionKind.List,
                        ElementOrValueType = innerNamed.TypeArguments[0],
                        ImmutableArrayKind = ImmutableArrayKind.NullableValueType,
                        TypeNamespace = "System.Collections.Immutable",
                        TypeName = "ImmutableArray",
                    };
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
                    return new CollectionTypeInfo
                    {
                        Kind = CollectionKind.List,
                        ElementOrValueType = namedType.TypeArguments[0],
                        ImmutableArrayKind = ImmutableArrayKind.ValueType,
                        TypeNamespace = ns,
                        TypeName = name,
                    };
                }

                if (IsKnownSingleElementCollectionType(ns, name))
                {
                    return new CollectionTypeInfo
                    {
                        Kind = CollectionKind.List,
                        ElementOrValueType = namedType.TypeArguments[0],
                        TypeNamespace = ns,
                        TypeName = name,
                    };
                }

                return null;
            }

            if (
                originalDef.Arity == 2
                && TryMatchKnownDictionaryType(ns, name, out var comparerProp)
            )
            {
                return new CollectionTypeInfo
                {
                    Kind = CollectionKind.Dictionary,
                    KeyType = namedType.TypeArguments[0],
                    ElementOrValueType = namedType.TypeArguments[1],
                    DictionaryComparerPropertyName = comparerProp,
                    TypeNamespace = ns,
                    TypeName = name,
                };
            }

            return null;
        } // What turns the built elements, a fresh array the result may keep, into the collection type

        // the model declares: a constructor or factory method, sometimes inside a read-only wrapper.
        // No callee at all means that the array itself is the collection.
        private static (
            string Wrapper,
            string Callee,
            FactoryArguments Arguments
        ) SelectListFactory(CollectionTypeInfo collectionInfo)
        {
            const string generic = "global::System.Collections.Generic";
            const string objectModel = "global::System.Collections.ObjectModel";
            const string immutable = "global::System.Collections.Immutable";

            var (wrapper, callee) = (collectionInfo.TypeNamespace, collectionInfo.TypeName) switch
            {
                ("System", "Array") => (String.Empty, String.Empty),
                ("System.Collections.Generic", "List" or "IList" or "ICollection") => (
                    String.Empty,
                    $"new {generic}.List"
                ),
                ("System.Collections.Generic", "HashSet" or "ISet") => (
                    String.Empty,
                    $"new {generic}.HashSet"
                ),
                ("System.Collections.Generic", "IReadOnlySet") => (
                    $"new {objectModel}.ReadOnlySet",
                    $"new {generic}.HashSet"
                ),
                ("System.Collections.Generic", "SortedSet") => (
                    String.Empty,
                    $"new {generic}.SortedSet"
                ),
                ("System.Collections.ObjectModel", "Collection") => (
                    $"new {objectModel}.Collection",
                    $"new {generic}.List"
                ),
                ("System.Collections.ObjectModel", "ReadOnlyCollection") => (
                    String.Empty,
                    $"new {objectModel}.ReadOnlyCollection"
                ),
                ("System.Collections.Immutable", "ImmutableList" or "IImmutableList") => (
                    String.Empty,
                    $"{immutable}.ImmutableList.CreateRange"
                ),
                ("System.Collections.Immutable", "ImmutableHashSet" or "IImmutableSet") => (
                    String.Empty,
                    $"{immutable}.ImmutableHashSet.CreateRange"
                ),
                ("System.Collections.Immutable", "ImmutableSortedSet") => (
                    String.Empty,
                    $"{immutable}.ImmutableSortedSet.CreateRange"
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
            const string generic = "global::System.Collections.Generic";
            const string immutable = "global::System.Collections.Immutable";
            const string dictionary = $"new {generic}.Dictionary";

            return (collectionInfo.TypeNamespace, collectionInfo.TypeName) switch
            {
                ("System.Collections.Generic", "SortedDictionary") => (
                    $"new {generic}.SortedDictionary",
                    dictionary,
                    FactoryArguments.ItemsThenComparer
                ),
                ("System.Collections.Generic", "SortedList") => (
                    $"new {generic}.SortedList",
                    dictionary,
                    FactoryArguments.ItemsThenComparer
                ),
                ("System.Collections.Generic", "IReadOnlyDictionary")
                or ("System.Collections.ObjectModel", "ReadOnlyDictionary") => (
                    "new global::System.Collections.ObjectModel.ReadOnlyDictionary",
                    dictionary,
                    FactoryArguments.ItemsThenComparer
                ),
                ("System.Collections.Concurrent", "ConcurrentDictionary") => (
                    String.Empty,
                    "new global::System.Collections.Concurrent.ConcurrentDictionary",
                    FactoryArguments.ItemsThenComparer
                ),
                ("System.Collections.Immutable", "ImmutableDictionary" or "IImmutableDictionary") =>
                    (
                        String.Empty,
                        $"{immutable}.ImmutableDictionary.CreateRange",
                        FactoryArguments.ComparerThenItems
                    ),
                ("System.Collections.Immutable", "ImmutableSortedDictionary") => (
                    String.Empty,
                    $"{immutable}.ImmutableSortedDictionary.CreateRange",
                    FactoryArguments.Items
                ),
                ("System.Collections.Frozen", "FrozenDictionary") => (
                    String.Empty,
                    "global::System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary",
                    FactoryArguments.ItemsThenComparer
                ),
                // Dictionary and IDictionary.
                _ => (String.Empty, dictionary, FactoryArguments.ItemsThenComparer),
            };
        }

        private static bool IsImmutableArrayType(INamedTypeSymbol namedType)
        {
            var originalDef = namedType.OriginalDefinition;
            return originalDef is { Arity: 1, ContainingType: null }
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

        private static Identifier FormatBuildLocalIdentifier(string backingFieldName)
        {
            // Backing field names are unique and start with an underscore, so the locals of the
            // generated Build method are unique too and never hide a field.
            return new Identifier(backingFieldName.TrimStart('_'));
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
    }
}
