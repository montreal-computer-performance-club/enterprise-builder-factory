using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

/// <summary>
/// A collection type as a model declares it: a <see cref="CollectionTypeDefinition"/> and its type
/// arguments.
/// </summary>
internal sealed class CollectionType
{
    private readonly string _elementOrValueTypeName;

    // The key type of a dictionary.
    private readonly string? _keyTypeName;

    private CollectionType(
        ITypeSymbol declaredType,
        CollectionTypeDefinition definition,
        ImmutableArray<ITypeSymbol> typeArguments,
        bool isNullableValueType
    )
    {
        Definition = definition;
        TypeArguments = typeArguments;

        if (definition.IsImmutableArray)
        {
            ImmutableArrayKind = isNullableValueType
                ? ImmutableArrayKind.NullableValueType
                : ImmutableArrayKind.ValueType;
        }

        ElementOrValueType = typeArguments[^1];
        _elementOrValueTypeName = GetName(ElementOrValueType);
        if (definition.Kind == CollectionKind.Dictionary)
        {
            _keyTypeName = GetName(
                typeArguments[0].WithNullableAnnotation(NullableAnnotation.NotAnnotated)
            );
        }

        FactoryTypeArguments = _keyTypeName is null
            ? [_elementOrValueTypeName]
            : [_keyTypeName, _elementOrValueTypeName];

        if (ImmutableArrayKind == ImmutableArrayKind.None)
        {
            SlotSourceTypeName = GetName(
                declaredType.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
            );
            SourceInputParameterTypeName = GetName(
                declaredType.WithNullableAnnotation(NullableAnnotation.Annotated)
            );
        }
        else
        {
            const string collections = "global::System.Collections";
            SlotSourceTypeName = $"{collections}.Generic.IReadOnlyList<{_elementOrValueTypeName}>";
            SourceInputParameterTypeName =
                $"{collections}.Immutable.ImmutableArray<{_elementOrValueTypeName}>";
            if (isNullableValueType)
            {
                SourceInputParameterTypeName += "?";
            }
        }
    }

    public CollectionTypeDefinition Definition { get; }

    // The element type of a list, or the key and value types of a dictionary.
    public ImmutableArray<ITypeSymbol> TypeArguments { get; }
    public ITypeSymbol ElementOrValueType { get; }
    public ImmutableArrayKind ImmutableArrayKind { get; } = ImmutableArrayKind.None;

    // The type a slot holds the collection of the model as. An ImmutableArray is a struct, so it
    // is held as the list it implements.
    public string SlotSourceTypeName { get; }

    // The type a With method takes the collection of the model as.
    public string SourceInputParameterTypeName { get; }

    // The type arguments of the call that creates the collection from its built elements.
    public ImmutableArray<string> FactoryTypeArguments { get; }

    /// <summary>
    /// Recognizes a type as a collection the generator knows.
    /// </summary>
    public static CollectionType? TryCreate(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol arrayType)
        {
            return arrayType.Rank == 1
                ? TryCreate(
                    type,
                    CollectionTypeDefinition.Array,
                    [arrayType.ElementType],
                    isNullableValueType: false
                )
                : null;
        }

        var namedType = type as INamedTypeSymbol;
        var isNullableValueType =
            namedType is
            {
                OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
                TypeArguments.Length: 1
            };
        if (isNullableValueType)
        {
            namedType = namedType!.TypeArguments[0] as INamedTypeSymbol;
        }

        if (
            namedType is null
            || CollectionTypeDefinition.TryFind(namedType) is not { } definition
            // Only a struct can be made nullable that way.
            || (isNullableValueType && !definition.IsImmutableArray)
        )
        {
            return null;
        }

        return TryCreate(type, definition, namedType.TypeArguments, isNullableValueType);
    }

    // The type arguments of the builder a slot holds the collection in. Elements that have a
    // builder of their own take two: the element as the model declares it, and its builder.
    public ImmutableArray<string> GetSlotBuilderTypeArguments(INamedTypeSymbol? elementBuilderType)
    {
        var elementTypeArguments = elementBuilderType is null
            ? ImmutableArray.Create(_elementOrValueTypeName)
            : ImmutableArray.Create(
                GetName(ElementOrValueType.WithNullableAnnotation(NullableAnnotation.NotAnnotated)),
                GetName(elementBuilderType.WithNullableAnnotation(NullableAnnotation.NotAnnotated))
            );

        return _keyTypeName is null
            ? elementTypeArguments
            : elementTypeArguments.Insert(0, _keyTypeName);
    }

    private static CollectionType? TryCreate(
        ITypeSymbol declaredType,
        CollectionTypeDefinition definition,
        ImmutableArray<ITypeSymbol> typeArguments,
        bool isNullableValueType
    )
    {
        foreach (var typeArgument in typeArguments)
        {
            if (typeArgument.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer)
            {
                return null;
            }
        }

        return new CollectionType(declaredType, definition, typeArguments, isNullableValueType);
    }

    private static string GetName(ITypeSymbol type)
    {
        return type.ToDisplayString(Constants.TypeDisplayFormat);
    }
}
