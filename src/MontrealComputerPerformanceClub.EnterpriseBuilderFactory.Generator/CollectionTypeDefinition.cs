using Microsoft.CodeAnalysis;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

/// <summary>
/// A collection type the generator knows, without its type arguments: which builder holds it in a
/// slot, and what creates it from its built elements.
/// </summary>
internal sealed class CollectionTypeDefinition
{
    private const string Generic = "System.Collections.Generic";
    private const string ObjectModel = "System.Collections.ObjectModel";
    private const string Concurrent = "System.Collections.Concurrent";
    private const string Immutable = "System.Collections.Immutable";
    private const string Frozen = "System.Collections.Frozen";

    private const string NewList = $"new global::{Generic}.List";
    private const string NewHashSet = $"new global::{Generic}.HashSet";
    private const string NewDictionary = $"new global::{Generic}.Dictionary";
    private const string NewReadOnlyDictionary = $"new global::{ObjectModel}.ReadOnlyDictionary";

    // Wraps the array of built elements without copying it.
    private const string AsImmutableArray =
        "global::System.Runtime.InteropServices.ImmutableCollectionsMarshal.AsImmutableArray";

    /// <summary>
    /// The array of a single dimension. It is no named type, so it is not found by its name.
    /// </summary>
    public static CollectionTypeDefinition Array { get; } =
        ListType("System", "Array", callee: String.Empty);

    private static readonly Dictionary<
        (string Namespace, string Name),
        CollectionTypeDefinition
    > KnownTypes = new[]
    {
        ListType(Generic, "List", NewList),
        ListType(Generic, "IList", NewList),
        ListType(Generic, "ICollection", NewList),
        ListType(Generic, "HashSet", NewHashSet),
        ListType(Generic, "ISet", NewHashSet),
        ListType(
            Generic,
            "IReadOnlySet",
            NewHashSet,
            wrapper: $"new global::{ObjectModel}.ReadOnlySet"
        ),
        ListType(Generic, "SortedSet", $"new global::{Generic}.SortedSet"),
        // The read-only interfaces that an ImmutableArray implements are built as one.
        ListType(Generic, "IReadOnlyList", AsImmutableArray),
        ListType(Generic, "IReadOnlyCollection", AsImmutableArray),
        ListType(Generic, "IEnumerable", AsImmutableArray),
        ListType(
            ObjectModel,
            "Collection",
            NewList,
            wrapper: $"new global::{ObjectModel}.Collection"
        ),
        ListType(
            ObjectModel,
            "ReadOnlyCollection",
            $"new global::{ObjectModel}.ReadOnlyCollection"
        ),
        ListType(Immutable, "ImmutableArray", AsImmutableArray, isImmutableArray: true),
        ListType(Immutable, "ImmutableList", $"global::{Immutable}.ImmutableList.CreateRange"),
        ListType(Immutable, "IImmutableList", $"global::{Immutable}.ImmutableList.CreateRange"),
        ListType(
            Immutable,
            "ImmutableHashSet",
            $"global::{Immutable}.ImmutableHashSet.CreateRange"
        ),
        ListType(Immutable, "IImmutableSet", $"global::{Immutable}.ImmutableHashSet.CreateRange"),
        ListType(
            Immutable,
            "ImmutableSortedSet",
            $"global::{Immutable}.ImmutableSortedSet.CreateRange"
        ),
        ListType(Frozen, "FrozenSet", $"global::{Frozen}.FrozenSet.ToFrozenSet"),
        DictionaryType(Generic, "Dictionary", NewDictionary, comparerProperty: "Comparer"),
        DictionaryType(Generic, "IDictionary", NewDictionary),
        DictionaryType(
            Generic,
            "IReadOnlyDictionary",
            NewDictionary,
            wrapper: NewReadOnlyDictionary
        ),
        DictionaryType(
            Generic,
            "SortedDictionary",
            NewDictionary,
            wrapper: $"new global::{Generic}.SortedDictionary"
        ),
        DictionaryType(
            Generic,
            "SortedList",
            NewDictionary,
            wrapper: $"new global::{Generic}.SortedList"
        ),
        DictionaryType(
            ObjectModel,
            "ReadOnlyDictionary",
            NewDictionary,
            wrapper: NewReadOnlyDictionary
        ),
        DictionaryType(
            Concurrent,
            "ConcurrentDictionary",
            $"new global::{Concurrent}.ConcurrentDictionary",
            comparerProperty: "Comparer"
        ),
        DictionaryType(
            Immutable,
            "ImmutableDictionary",
            $"global::{Immutable}.ImmutableDictionary.CreateRange",
            FactoryArguments.ComparerThenItems,
            comparerProperty: "KeyComparer"
        ),
        DictionaryType(
            Immutable,
            "IImmutableDictionary",
            $"global::{Immutable}.ImmutableDictionary.CreateRange",
            FactoryArguments.ComparerThenItems
        ),
        DictionaryType(
            Immutable,
            "ImmutableSortedDictionary",
            $"global::{Immutable}.ImmutableSortedDictionary.CreateRange",
            FactoryArguments.Items
        ),
        DictionaryType(
            Frozen,
            "FrozenDictionary",
            $"global::{Frozen}.FrozenDictionary.ToFrozenDictionary",
            comparerProperty: "Comparer"
        ),
    }.ToDictionary(static definition => (definition.Namespace, definition.Name));

    private CollectionTypeDefinition() { }

    public required string Namespace { get; init; }
    public required string Name { get; init; }
    public required CollectionKind Kind { get; init; }

    // ImmutableArray is the one struct among the collections.
    public bool IsImmutableArray { get; init; }

    // The property that gives the comparer of a dictionary, for a rebuilt one to keep it.
    public string? ComparerPropertyName { get; init; }

    // What turns the built elements, a fresh array the result may keep, into the collection: a
    // constructor or factory method, sometimes inside a read-only wrapper. No callee at all means
    // that the array itself is the collection.
    public required string FactoryCallee { get; init; }
    public string FactoryWrapperCallee { get; init; } = String.Empty;
    public FactoryArguments FactoryArguments { get; init; } = FactoryArguments.Items;

    public int Arity
    {
        get { return Kind == CollectionKind.Dictionary ? 2 : 1; }
    }

    // The builder a slot holds the collection in, without its type arguments.
    public string SlotBuilderTypeName
    {
        get
        {
            return Kind == CollectionKind.Dictionary
                ? Constants.DictionaryBuilderQualifiedName
                : Constants.ListBuilderQualifiedName;
        }
    }

    /// <summary>
    /// Finds the definition of a named type, whatever its type arguments are.
    /// </summary>
    public static CollectionTypeDefinition? TryFind(INamedTypeSymbol type)
    {
        var originalDefinition = type.OriginalDefinition;
        if (
            originalDefinition.Arity is not (1 or 2)
            || originalDefinition.ContainingType is not null
            || originalDefinition.ContainingNamespace.IsGlobalNamespace
        )
        {
            return null;
        }

        var name = (
            originalDefinition.ContainingNamespace.ToDisplayString(),
            originalDefinition.Name
        );
        return
            KnownTypes.TryGetValue(name, out var definition)
            && definition.Arity == originalDefinition.Arity
            ? definition
            : null;
    }

    // The function that makes the slot's builder from the model's collection. Elements that have
    // a builder of their own are held in slots too.
    public string GetPromoteFunction(bool elementsHaveBuilder)
    {
        var function = (Kind, elementsHaveBuilder) switch
        {
            (CollectionKind.Dictionary, false) => "PromoteDictionary",
            (CollectionKind.Dictionary, true) => "PromoteBuildableDictionary",
            (_, false) => "PromoteList",
            (_, true) => "PromoteBuildableList",
        };
        return $"{Constants.BuilderCollectionsQualifiedName}.{function}";
    }

    private static CollectionTypeDefinition ListType(
        string @namespace,
        string name,
        string callee,
        string wrapper = "",
        bool isImmutableArray = false
    )
    {
        return new CollectionTypeDefinition
        {
            Namespace = @namespace,
            Name = name,
            Kind = CollectionKind.List,
            IsImmutableArray = isImmutableArray,
            FactoryCallee = callee,
            FactoryWrapperCallee = wrapper,
        };
    }

    private static CollectionTypeDefinition DictionaryType(
        string @namespace,
        string name,
        string callee,
        FactoryArguments arguments = FactoryArguments.ItemsThenComparer,
        string wrapper = "",
        string? comparerProperty = null
    )
    {
        return new CollectionTypeDefinition
        {
            Namespace = @namespace,
            Name = name,
            Kind = CollectionKind.Dictionary,
            ComparerPropertyName = comparerProperty,
            FactoryCallee = callee,
            FactoryWrapperCallee = wrapper,
            FactoryArguments = arguments,
        };
    }
}
