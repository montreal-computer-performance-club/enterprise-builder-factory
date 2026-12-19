using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;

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

                spec = new ObjectSlotBuilderPropertySpec
                {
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
                    BackingFieldIdentifier = backingFieldName,
                    BuildLocalIdentifier = FormatBuildLocalIdentifier(backingFieldName.Name),
                    BuildNullHandling = isNonNullableReference
                        ? NullHandling.Throw
                        : NullHandling.Accept,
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

            spec = new ScalarBuilderPropertySpec
            {
                AccessibilityKeyword = accessibilityKeyword,
                TypeName = builderPropertyType.ToDisplayString(Constants.TypeDisplayFormat),
                PropertyIdentifier = propertyIdentifier,
                WithMethodIdentifier = withMethodIdentifier,
                ParameterIdentifier = parameterIdentifier,
                BuildNullHandling = buildNullHandling,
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

        private CollectionSlotBuilderPropertySpec? TryCreateCollectionPropertySpec(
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
            if (CollectionType.TryCreate(propertyType) is not { } collectionType)
            {
                return null;
            }

            var definition = collectionType.Definition;
            var backingFieldIdentifier = fieldNameSet.Allocate(camelName);

            var nestedElementBuilder = TryFindNestedBuilderType(
                collectionType.ElementOrValueType,
                builderSymbol,
                cancellationToken
            );
            var slotBuilderTypeArguments = collectionType.GetSlotBuilderTypeArguments(
                nestedElementBuilder
            );
            var sourceInputParameterTypeName = collectionType.SourceInputParameterTypeName;

            // A collection of plain elements whose builder is the very type the model declares takes
            // that type through the overload for the builder.
            var emitSourceWithOverload =
                nestedElementBuilder is not null
                || !String.Equals(
                    $"{definition.SlotBuilderTypeName}<{String.Join(", ", slotBuilderTypeArguments)}>?",
                    sourceInputParameterTypeName,
                    StringComparison.Ordinal
                );

            return new CollectionSlotBuilderPropertySpec
            {
                CollectionKind = definition.Kind,
                AccessibilityKeyword = accessibilityKeyword,
                PropertyIdentifier = propertyIdentifier,
                WithMethodIdentifier = withMethodIdentifier,
                ParameterIdentifier = parameterIdentifier,
                SlotSourceTypeName = collectionType.SlotSourceTypeName,
                SlotBuilderTypeName = definition.SlotBuilderTypeName,
                SlotBuilderTypeArguments = slotBuilderTypeArguments,
                SourceInputParameterTypeName = sourceInputParameterTypeName,
                EmitSourceWithOverload = emitSourceWithOverload,
                ImmutableArrayKind = collectionType.ImmutableArrayKind,
                PromoteFunction = definition.GetPromoteFunction(
                    elementsHaveBuilder: nestedElementBuilder is not null
                ),
                PromoteComparerProperty = definition.ComparerPropertyName ?? String.Empty,
                FactoryCallee = definition.FactoryCallee,
                FactoryWrapperCallee = definition.FactoryWrapperCallee,
                FactoryArguments = definition.FactoryArguments,
                FactoryTypeArguments = collectionType.FactoryTypeArguments,
                BackingFieldIdentifier = backingFieldIdentifier,
                BuildLocalIdentifier = FormatBuildLocalIdentifier(backingFieldIdentifier.Name),
                BuildNullHandling =
                    isNonNullableReference
                    && collectionType.ImmutableArrayKind == ImmutableArrayKind.None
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
