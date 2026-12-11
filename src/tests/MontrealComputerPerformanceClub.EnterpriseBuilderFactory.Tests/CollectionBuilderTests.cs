using System.Collections;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Reflection;
using MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Tests.Netex;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Tests;

public class CollectionBuilderTests
{
    [Test]
    public async Task BuildableLists_FluentAddAndWithIndex_SupportChainingCollectionExpressionsAndClearing()
    {
        var stopBuilder = new StopPlace.Builder()
            .WithId("STM:StopPlace:Lionel-Groulx")
            .WithQuays(quays =>
                quays
                    .Add(q =>
                        q.WithId("STM:Quay:LG-1").WithPublicCode("1").WithCompassBearing(65.0f)
                    )
                    .Add(q =>
                        q.WithId("STM:Quay:LG-2").WithPublicCode("2").WithCompassBearing(245.0f)
                    )
            );

        await Assert.That(stopBuilder.Quays!.Count).IsEqualTo(2);
        await Assert.That(stopBuilder.Quays[0].Id).IsEqualTo("STM:Quay:LG-1");
        await Assert.That(stopBuilder.Quays[1].PublicCode).IsEqualTo("2");

        // Mutate existing item in place via With(index, Action<Quay.Builder>) without disturbing other properties
        stopBuilder.WithQuays(quays =>
            quays.With(1, q =>
                q.WithPublicCode("2-GREEN").WithPresentation(p => p.WithColour("008E4F"))
            )
        );

        await Assert.That(stopBuilder.Quays[1].Id).IsEqualTo("STM:Quay:LG-2");
        await Assert.That(stopBuilder.Quays[1].CompassBearing).IsEqualTo(245.0f);
        await Assert.That(stopBuilder.Quays[1].PublicCode).IsEqualTo("2-GREEN");
        await Assert.That(stopBuilder.Quays[1].Presentation?.Colour).IsEqualTo("008E4F");

        // Replace item via With(index, Quay.Builder)
        stopBuilder.WithQuays(quays =>
            quays.With(0, new Quay.Builder().WithId("STM:Quay:LG-1-NEW"))
        );
        await Assert.That(stopBuilder.Quays[0].Id).IsEqualTo("STM:Quay:LG-1-NEW");
        await Assert.That(stopBuilder.Quays[0].CompassBearing).IsNull();

        // Out-of-bounds With throws ArgumentOutOfRangeException
        await Assert
            .That(() => stopBuilder.WithQuays(quays => quays.With(2, q => q.WithPublicCode("X"))))
            .Throws<ArgumentOutOfRangeException>();
        await Assert
            .That(() => stopBuilder.WithQuays(quays => quays.With(-1, q => q.WithPublicCode("X"))))
            .Throws<ArgumentOutOfRangeException>();

        // Clearing via WithQuays(null) resolves unambiguously
        stopBuilder.WithQuays(null);
        await Assert.That(stopBuilder.Quays).IsNull();

        // Null configure delegate throws before auto-instantiating the collection slot
        await Assert
            .That(() => stopBuilder.WithQuays((Action<ListBuilder<Quay, Quay.Builder>>)null!))
            .Throws<ArgumentNullException>()
            .WithParameterName("configure");
        await Assert.That(stopBuilder.Quays).IsNull();

        // Object initializer with C# 12 collection expression
        var initializedBuilder = new StopPlace.Builder
        {
            Id = "STM:StopPlace:Jean-Talon",
            Quays = [new Quay.Builder { Id = "STM:Quay:JT-1", PublicCode = "1" }],
        };
        initializedBuilder.Quays.Add(q => q.WithId("STM:Quay:JT-2").WithPublicCode("2"));
        await Assert.That(initializedBuilder.Quays.Count).IsEqualTo(2);
        await Assert.That(initializedBuilder.Quays[1].Id).IsEqualTo("STM:Quay:JT-2");
    }

    [Test]
    public async Task BuildableLists_TwoLevelCopyOnWrite_PromotesOuterListAndIndividualElementsLazily()
    {
        var quay0 = new Quay
        {
            Id = "STM:Quay:0",
            Name = new MultilingualString("Quai 0", "fr-CA"),
            PublicCode = "Q0",
        };
        var quay1 = new Quay
        {
            Id = "STM:Quay:1",
            Name = new MultilingualString("Quai 1", "fr-CA"),
            PublicCode = "Q1",
        };

        var existingStop = new StopPlace
        {
            Id = "STM:StopPlace:Snowdon",
            Name = new MultilingualString("Station Snowdon", "fr-CA"),
            StopPlaceType = StopTypeEnumeration.MetroStation,
            Quays = [quay0, quay1],
        };

        var builder = new StopPlace.Builder(existingStop);

        var quaysField = typeof(StopPlace.Builder).GetField(
            "_quays",
            BindingFlags.NonPublic | BindingFlags.Instance
        )!;

        // Level 1 CoW: Before accessing Quays, _quays holds the original IReadOnlyList<Quay> reference directly
        await Assert
            .That(GetUnionSlotValue(quaysField, builder))
            .IsSameReferenceAs(existingStop.Quays);

        // Mutate ONLY element 0 via With(0, ...)
        builder.WithQuays(quays => quays.With(0, q => q.WithPublicCode("Q0-MODIFIED")));

        var builderListInstance = GetUnionSlotValue(quaysField, builder)!;
        var itemsField = builderListInstance
            .GetType()
            .GetField("_items", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var internalSlotList = (IList)itemsField.GetValue(builderListInstance)!;

        // Level 2 CoW: Element 0 is promoted to Quay.Builder, while sibling Element 1 STILL holds untouched quay1!
        await Assert.That(UnwrapSlotStruct(internalSlotList[0]!)).IsTypeOf<Quay.Builder>();
        await Assert.That(UnwrapSlotStruct(internalSlotList[1]!)).IsSameReferenceAs(quay1);

        // Original immutable quay0 is untouched
        await Assert.That(quay0.PublicCode).IsEqualTo("Q0");
        await Assert.That(builder.Quays![0].PublicCode).IsEqualTo("Q0-MODIFIED");
        await Assert.That(builder.Quays[0].Name).IsEqualTo(quay0.Name);

        // Reading builder.Quays[1] promotes element 1 on demand
        var promotedQuay1 = builder.Quays[1];
        await Assert.That(promotedQuay1.PublicCode).IsEqualTo("Q1");
        await Assert.That(UnwrapSlotStruct(internalSlotList[1]!)).IsSameReferenceAs(promotedQuay1);
    }

    [Test]
    public async Task BuildableDictionaries_FluentWithKeyAndTwoLevelCopyOnWrite_PreservesComparerAndPromotesEntriesLazily()
    {
        var quayNorth = new Quay
        {
            Id = "STM:Quay:North",
            Name = new MultilingualString("Quai Nord", "fr-CA"),
            PublicCode = "N",
        };
        var quaySouth = new Quay
        {
            Id = "STM:Quay:South",
            Name = new MultilingualString("Quai Sud", "fr-CA"),
            PublicCode = "S",
        };

        var frozenByCode = new Dictionary<string, Quay>(StringComparer.OrdinalIgnoreCase)
        {
            ["NORTH"] = quayNorth,
            ["SOUTH"] = quaySouth,
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

        var immutableByCode = ImmutableDictionary
            .CreateBuilder<string, Quay>(StringComparer.OrdinalIgnoreCase)
            .ToImmutable();
        immutableByCode = immutableByCode.Add("NORTH", quayNorth);

        var existingHub = new Netex.TransportNetworkHub
        {
            Id = "STM:Hub:Berri",
            FrozenQuaysByCode = frozenByCode,
            ImmutableQuaysByCode = immutableByCode,
        };

        var builder = new Netex.TransportNetworkHub.Builder(existingHub);

        var frozenField = typeof(Netex.TransportNetworkHub.Builder).GetField(
            "_frozenQuaysByCode",
            BindingFlags.NonPublic | BindingFlags.Instance
        )!;

        // Level 1 CoW: Holds original FrozenDictionary reference before mutation
        await Assert.That(GetUnionSlotValue(frozenField, builder)).IsSameReferenceAs(frozenByCode);

        // Mutate "north" (lowercase -> exercises preserved OrdinalIgnoreCase comparer!) and auto-insert new "EAST"
        builder.WithFrozenQuaysByCode(dict =>
            dict.With("north", q => q.WithCompassBearing(15.0f))
                .With("EAST", q => q.WithId("STM:Quay:East").WithPublicCode("E"))
        );

        var builderDictInstance = GetUnionSlotValue(frozenField, builder)!;
        var entriesField = builderDictInstance
            .GetType()
            .GetField("_entries", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var internalDict = (IDictionary)entriesField.GetValue(builderDictInstance)!;

        // Level 2 CoW: "NORTH" and "EAST" hold Quay.Builder, while untouched "SOUTH" STILL holds original quaySouth!
        await Assert.That(UnwrapSlotStruct(internalDict["NORTH"]!)).IsTypeOf<Quay.Builder>();
        await Assert.That(UnwrapSlotStruct(internalDict["EAST"]!)).IsTypeOf<Quay.Builder>();
        await Assert.That(UnwrapSlotStruct(internalDict["SOUTH"]!)).IsSameReferenceAs(quaySouth);

        await Assert.That(builder.FrozenQuaysByCode!["NORTH"].Id).IsEqualTo("STM:Quay:North");
        await Assert.That(builder.FrozenQuaysByCode["NORTH"].CompassBearing).IsEqualTo(15.0f);
        await Assert.That(builder.FrozenQuaysByCode["east"].PublicCode).IsEqualTo("E");

        // ImmutableDictionary also preserves KeyComparer (OrdinalIgnoreCase)
        builder.WithImmutableQuaysByCode(dict =>
            dict.With("north", q => q.WithPublicCode("N-IMM"))
        );
        await Assert.That(builder.ImmutableQuaysByCode!["NORTH"].PublicCode).IsEqualTo("N-IMM");
        await Assert.That(builder.ImmutableQuaysByCode["NORTH"].Id).IsEqualTo("STM:Quay:North");

        // Enumerating BuilderDictionary promotes remaining unpromoted entries ("SOUTH") without modifying-during-enumeration errors
        var allKeysAndIds = builder
            .FrozenQuaysByCode.Select(kvp => (kvp.Key, kvp.Value.Id))
            .ToArray();
        await Assert.That(allKeysAndIds.Length).IsEqualTo(3);
        await Assert.That(UnwrapSlotStruct(internalDict["SOUTH"]!)).IsTypeOf<Quay.Builder>();
    }

    [Test]
    public async Task ImmutableFrozenAndScalarCollections_CopyOnWriteIsolatesMutationsFromSourceModels()
    {
        var quay = new Quay
        {
            Id = "STM:Quay:1",
            Name = new MultilingualString("Quai 1", "fr-CA"),
            PublicCode = "Q1",
        };

        var sourceTags = new List<string> { "metro", "accessible" };
        var sourceMetadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["operator"] = "STM",
        };

        var hub = new Netex.TransportNetworkHub
        {
            Id = "STM:Hub:1",
            ArrayQuays = [quay],
            ImmutableQuays = [quay],
            NullableImmutableQuays = [quay],
            ImmutableListQuays = [quay],
            FrozenQuays = FrozenSet.Create(quay),
            Tags = sourceTags,
            MutableTags = sourceTags,
            ImmutableTags = ["orange", "green"],
            FrozenTags = FrozenSet.Create("zone-a"),
            ZoneFares = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["ZoneA"] = 375,
            }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase),
            Metadata = sourceMetadata,
        };

        var builder = new Netex.TransportNetworkHub.Builder(hub);

        // Mutating buildable ImmutableArray, NullableImmutableArray, Array, ImmutableList, and FrozenSet
        builder
            .WithArrayQuays(q => q.With(0, x => x.WithPublicCode("ARR")))
            .WithImmutableQuays(q => q.With(0, x => x.WithPublicCode("IMM-ARR")))
            .WithNullableImmutableQuays(q => q.With(0, x => x.WithPublicCode("NULL-IMM-ARR")))
            .WithImmutableListQuays(q => q.With(0, x => x.WithPublicCode("IMM-LIST")))
            .WithFrozenQuays(q => q.With(0, x => x.WithPublicCode("FROZEN-SET")));

        await Assert.That(builder.ArrayQuays![0].PublicCode).IsEqualTo("ARR");
        await Assert.That(builder.ImmutableQuays![0].PublicCode).IsEqualTo("IMM-ARR");
        await Assert.That(builder.NullableImmutableQuays![0].PublicCode).IsEqualTo("NULL-IMM-ARR");
        await Assert.That(builder.ImmutableListQuays![0].PublicCode).IsEqualTo("IMM-LIST");
        await Assert.That(builder.FrozenQuays![0].PublicCode).IsEqualTo("FROZEN-SET");
        await Assert.That(quay.PublicCode).IsEqualTo("Q1");

        // Mutating scalar collections does NOT mutate original List<string> or Dictionary<string, string>
        builder
            .WithTags(t => t.With(0, "tramway"))
            .WithMutableTags(t => t.Add("night-bus").Add("express"))
            .WithImmutableTags(t => t.Add("blue"))
            .WithFrozenTags(t => t.Add("zone-b"))
            .WithZoneFares(d => d.With("zonea", 400).With("ZoneB", 475))
            .WithMetadata(d => d.With("OPERATOR", "ARTM").With("region", "Montreal"));

        await Assert.That(sourceTags).IsEquivalentTo(["metro", "accessible"]);
        await Assert.That(sourceMetadata["operator"]).IsEqualTo("STM");
        await Assert.That(sourceMetadata.ContainsKey("region")).IsFalse();

        await Assert.That(builder.Tags!).IsEquivalentTo(["tramway", "accessible"]);
        await Assert
            .That(builder.MutableTags!)
            .IsEquivalentTo(["metro", "accessible", "night-bus", "express"]);
        await Assert.That(builder.ImmutableTags!).IsEquivalentTo(["orange", "green", "blue"]);
        await Assert.That(builder.FrozenTags!).IsEquivalentTo(["zone-a", "zone-b"]);
        await Assert.That(builder.ZoneFares!["ZoneA"]).IsEqualTo(400);
        await Assert.That(builder.ZoneFares["ZoneB"]).IsEqualTo(475);
        await Assert.That(builder.Metadata!["operator"]).IsEqualTo("ARTM");
        await Assert.That(builder.Metadata["region"]).IsEqualTo("Montreal");

        // Default (uninitialized) ImmutableArray maps to null on builder until configured
        var defaultHub = new Netex.TransportNetworkHub { Id = "STM:Hub:Default" };
        var defaultBuilder = new Netex.TransportNetworkHub.Builder(defaultHub);
        await Assert.That(defaultBuilder.ImmutableQuays).IsNull();
        await Assert.That(defaultBuilder.NullableImmutableQuays).IsNull();
        await Assert.That(defaultBuilder.ImmutableTags).IsNull();

        // Property named 'Source' compiles and works without lambda parameter name collisions
        defaultBuilder.WithSource(s => s.Add(q => q.WithId("STM:Quay:FromSourceProp")));
        await Assert.That(defaultBuilder.Source![0].Id).IsEqualTo("STM:Quay:FromSourceProp");

        // Clearing scalar IList / IDictionary properties via With*(null) resolves unambiguously
        builder.WithMutableTags(null).WithMetadata(null);
        await Assert.That(builder.MutableTags).IsNull();
        await Assert.That(builder.Metadata).IsNull();
    }

    private static object? GetUnionSlotValue(FieldInfo slotField, object builderInstance)
    {
        var slotStruct = slotField.GetValue(builderInstance)!;
        return UnwrapSlotStruct(slotStruct);
    }

    private static object? UnwrapSlotStruct(object slotStruct)
    {
        var valueProp = slotStruct.GetType().GetProperty("Value")!;
        return valueProp.GetValue(slotStruct);
    }
}
