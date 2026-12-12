using System.Collections;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Reflection;
using MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Tests.Netex;
using MontrealComputerPerformanceClub.Transmodel.Netex;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Tests;

public class BuildTests
{
    [Test]
    public async Task Build_BuilderThatWasOnlyRead_ReturnsTheModelItWasCreatedFrom()
    {
        var line = CreateLine();
        var builder = new Line.Builder(line);

        await Assert.That(builder.Build()).IsSameReferenceAs(line);

        // Reading through nested builders promotes their slots, and changes nothing
        await Assert.That(builder.Presentation!.Colour).IsEqualTo("EF8122");
        await Assert
            .That(builder.AccessibilityAssessment!.Limitation!.WheelchairAccess)
            .IsEqualTo(LimitationStatusEnumeration.True);

        await Assert.That(builder.Build()).IsSameReferenceAs(line);

        // Putting back the immutable a slot already held is not a change either
        builder.WithPresentation(line.Presentation).WithContactDetails(line.ContactDetails);

        await Assert.That(builder.Build()).IsSameReferenceAs(line);
    }

    [Test]
    public async Task Build_ScalarWrite_BuildsNewModelThatSharesUntouchedChildrenAndIsReturnedUntilNextWrite()
    {
        var line = CreateLine();
        var builder = new Line.Builder(line);

        builder.PublicCode = "2-ORANGE";
        var built = builder.Build();

        await Assert.That(built).IsNotSameReferenceAs(line);
        await Assert.That(built.PublicCode).IsEqualTo("2-ORANGE");
        await Assert.That(built.Id).IsEqualTo(line.Id);
        await Assert.That(built.Name).IsEqualTo(line.Name);
        await Assert.That(built.TransportMode).IsEqualTo(line.TransportMode);
        await Assert.That(built.Presentation).IsSameReferenceAs(line.Presentation);
        await Assert.That(built.ContactDetails).IsSameReferenceAs(line.ContactDetails);
        await Assert
            .That(built.AccessibilityAssessment)
            .IsSameReferenceAs(line.AccessibilityAssessment);
        await Assert.That(line.PublicCode).IsEqualTo("2");

        // The builder now equals what it built, without having been copied from it
        await Assert.That(builder.Build()).IsSameReferenceAs(built);

        builder.WithMonitored(false);
        var rebuilt = builder.Build();

        await Assert.That(rebuilt).IsNotSameReferenceAs(built);
        await Assert.That(rebuilt.Monitored).IsFalse();
        await Assert.That(rebuilt.PublicCode).IsEqualTo("2-ORANGE");
    }

    [Test]
    public async Task Build_WriteThroughNestedBuilders_RebuildsOnlyThePathToTheWrite()
    {
        var line = CreateLine();
        var builder = new Line.Builder(line);

        // No setter of the Line builder runs here: it has to notice what its nested builders built
        builder.AccessibilityAssessment!.Limitation!.WheelchairAccess =
            LimitationStatusEnumeration.False;
        var built = builder.Build();

        await Assert.That(built).IsNotSameReferenceAs(line);
        await Assert
            .That(built.AccessibilityAssessment)
            .IsNotSameReferenceAs(line.AccessibilityAssessment);
        await Assert
            .That(built.AccessibilityAssessment!.Limitation!.WheelchairAccess)
            .IsEqualTo(LimitationStatusEnumeration.False);
        await Assert
            .That(built.AccessibilityAssessment.Limitation.StepFreeAccess)
            .IsEqualTo(LimitationStatusEnumeration.True);
        await Assert.That(built.Presentation).IsSameReferenceAs(line.Presentation);
        await Assert.That(built.ContactDetails).IsSameReferenceAs(line.ContactDetails);
        await Assert
            .That(line.AccessibilityAssessment!.Limitation!.WheelchairAccess)
            .IsEqualTo(LimitationStatusEnumeration.True);

        // Nested builders stay in place across Build, so a later write one level up reuses the
        // limitation built the first time
        builder.AccessibilityAssessment.MobilityImpairedAccess =
            LimitationStatusEnumeration.Partial;
        var rebuilt = builder.Build();

        await Assert
            .That(rebuilt.AccessibilityAssessment!.MobilityImpairedAccess)
            .IsEqualTo(LimitationStatusEnumeration.Partial);
        await Assert
            .That(rebuilt.AccessibilityAssessment.Limitation)
            .IsSameReferenceAs(built.AccessibilityAssessment.Limitation);
    }

    [Test]
    public async Task Build_ListElements_SharesTheListWhenOnlyReadAndTheUntouchedElementsWhenWritten()
    {
        var stop = CreateStopPlace();
        var builder = new StopPlace.Builder(stop);

        // Reading an element promotes it to a builder, which builds the quay it came from
        await Assert.That(builder.Quays![1].PublicCode).IsEqualTo("Q1");
        await Assert.That(builder.Build()).IsSameReferenceAs(stop);

        builder.Quays[0].PublicCode = "Q0-MODIFIED";
        var built = builder.Build();

        await Assert.That(built).IsNotSameReferenceAs(stop);
        await Assert.That(built.Quays).IsNotSameReferenceAs(stop.Quays);
        await Assert.That(built.Quays.Count).IsEqualTo(2);
        await Assert.That(built.Quays[0]).IsNotSameReferenceAs(stop.Quays[0]);
        await Assert.That(built.Quays[0].PublicCode).IsEqualTo("Q0-MODIFIED");
        await Assert.That(built.Quays[0].Name).IsEqualTo(stop.Quays[0].Name);
        await Assert.That(built.Quays[1]).IsSameReferenceAs(stop.Quays[1]);
        await Assert.That(built.Presentation).IsSameReferenceAs(stop.Presentation);
        await Assert.That(stop.Quays[0].PublicCode).IsEqualTo("Q0");

        // Reading again after a build still changes nothing
        await Assert.That(builder.Quays[0].PublicCode).IsEqualTo("Q0-MODIFIED");
        await Assert.That(builder.Build()).IsSameReferenceAs(built);

        // Structural changes build a new list around the same quays
        builder.Quays.Add(q => q.WithId("STM:Quay:2").WithName(new MultilingualString("Quai 2")));
        var extended = builder.Build();

        await Assert.That(extended.Quays.Count).IsEqualTo(3);
        await Assert.That(extended.Quays[0]).IsSameReferenceAs(built.Quays[0]);
        await Assert.That(extended.Quays[1]).IsSameReferenceAs(stop.Quays[1]);
        await Assert.That(extended.Quays[2].Id).IsEqualTo("STM:Quay:2");
    }

    [Test]
    public async Task Build_ListElementBuilders_AreReplacedByWhatTheyBuiltAndDetachedFromTheList()
    {
        var stop = CreateStopPlace();
        var builder = new StopPlace.Builder(stop);

        var quayBuilder = builder.Quays![0];
        quayBuilder.PublicCode = "FIRST";
        var first = builder.Build();

        // The list holds the built quay again, not the builder that produced it
        var quaysField = typeof(StopPlace.Builder).GetField(
            "_quays",
            BindingFlags.NonPublic | BindingFlags.Instance
        )!;
        var listBuilder = UnwrapSlot(quaysField.GetValue(builder)!)!;
        var slots = (IList)
            listBuilder
                .GetType()
                .GetField("_items", BindingFlags.NonPublic | BindingFlags.Instance)!
                .GetValue(listBuilder)!;

        await Assert.That(UnwrapSlot(slots[0]!)).IsSameReferenceAs(first.Quays[0]);
        await Assert.That(UnwrapSlot(slots[1]!)).IsSameReferenceAs(stop.Quays[1]);

        // So a builder obtained before the build no longer writes to the list
        quayBuilder.PublicCode = "DETACHED";

        await Assert.That(builder.Build()).IsSameReferenceAs(first);
        await Assert.That(builder.Quays[0]).IsNotSameReferenceAs(quayBuilder);
        await Assert.That(builder.Quays[0].PublicCode).IsEqualTo("FIRST");
    }

    [Test]
    public async Task Build_DictionaryAccumulatedOverSeveralSnapshots_SharesEveryEntryThatDidNotChange()
    {
        var north = CreateQuay("North", "N");
        var south = CreateQuay("South", "S");
        var east = CreateQuay("East", "E");

        var hub = new TransportNetworkHub
        {
            Id = "STM:Hub:Berri",
            QuaysByCode = new Dictionary<string, Quay>
            {
                ["N"] = north,
                ["S"] = south,
                ["E"] = east,
            },
        };

        // One long-lived builder, a snapshot per round of updates
        var accumulator = new TransportNetworkHub.Builder(hub);

        accumulator.QuaysByCode!["N"].CompassBearing = 10.0f;
        var first = accumulator.Build();

        await Assert.That(first).IsNotSameReferenceAs(hub);
        await Assert.That(first.QuaysByCode).IsNotSameReferenceAs(hub.QuaysByCode);
        await Assert.That(first.QuaysByCode!["N"].CompassBearing).IsEqualTo(10.0f);
        await Assert.That(first.QuaysByCode["S"]).IsSameReferenceAs(south);
        await Assert.That(first.QuaysByCode["E"]).IsSameReferenceAs(east);

        // A round without updates, then one that only reads
        await Assert.That(accumulator.Build()).IsSameReferenceAs(first);
        await Assert.That(accumulator.QuaysByCode["S"].PublicCode).IsEqualTo("S");
        await Assert.That(accumulator.Build()).IsSameReferenceAs(first);

        accumulator.WithQuaysByCode(quays =>
            quays
                .With("S", q => q.WithCompassBearing(190.0f))
                .With("W", q => q.WithId("STM:Quay:West").WithName(new MultilingualString("W")))
        );
        var second = accumulator.Build();

        await Assert.That(second.QuaysByCode!.Count).IsEqualTo(4);
        await Assert.That(second.QuaysByCode["N"]).IsSameReferenceAs(first.QuaysByCode["N"]);
        await Assert.That(second.QuaysByCode["S"].CompassBearing).IsEqualTo(190.0f);
        await Assert.That(second.QuaysByCode["E"]).IsSameReferenceAs(east);
        await Assert.That(second.QuaysByCode["W"].Id).IsEqualTo("STM:Quay:West");

        // Earlier snapshots are untouched
        await Assert.That(first.QuaysByCode.Count).IsEqualTo(3);
        await Assert.That(first.QuaysByCode["S"]).IsSameReferenceAs(south);
        await Assert.That(north.CompassBearing).IsNull();

        accumulator.QuaysByCode.Remove("E");
        var third = accumulator.Build();

        await Assert.That(third.QuaysByCode!.Count).IsEqualTo(3);
        await Assert.That(third.QuaysByCode.ContainsKey("E")).IsFalse();
        await Assert.That(third.QuaysByCode["S"]).IsSameReferenceAs(second.QuaysByCode["S"]);
    }

    [Test]
    public async Task Build_BuilderCreatedEmpty_RequiresNonNullablePropertiesAndDefaultsCollections()
    {
        await Assert
            .That(() => new Line.Builder().WithId("STM:Line:2").Build())
            .Throws<InvalidOperationException>()
            .WithMessage("Line.Name must be set before calling Build().");

        var stop = new StopPlace.Builder()
            .WithId("STM:StopPlace:Snowdon")
            .WithName(new MultilingualString("Station Snowdon", "fr-CA"))
            .WithStopPlaceType(StopTypeEnumeration.MetroStation)
            .WithPresentation(p => p.WithColour("EF8122"))
            .Build();

        await Assert.That(stop.Id).IsEqualTo("STM:StopPlace:Snowdon");
        await Assert.That(stop.StopPlaceType).IsEqualTo(StopTypeEnumeration.MetroStation);
        await Assert.That(stop.Presentation!.Colour).IsEqualTo("EF8122");
        await Assert.That(stop.AccessibilityAssessment).IsNull();

        // A collection the model declares non-nullable is built empty rather than null
        await Assert.That(stop.Quays).IsNotNull();
        await Assert.That(stop.Quays.Count).IsEqualTo(0);

        var hub = new TransportNetworkHub.Builder { Id = "STM:Hub:Empty" }.Build();

        await Assert.That(hub.Quays.Count).IsEqualTo(0);
        await Assert.That(hub.ArrayQuays).IsNull();
        await Assert.That(hub.ImmutableQuays.IsDefault).IsTrue();
        await Assert.That(hub.NullableImmutableQuays).IsNull();
        await Assert.That(hub.QuaysByCode).IsNull();
    }

    [Test]
    public async Task Build_EveryCollectionKind_RoundTripsByReferenceAndRebuildsTheDeclaredType()
    {
        var quay = CreateQuay("1", "Q1");
        var tags = new List<string> { "metro", "accessible" };

        var hub = new TransportNetworkHub
        {
            Id = "STM:Hub:1",
            Quays = [quay],
            ArrayQuays = [quay],
            ImmutableQuays = [quay],
            NullableImmutableQuays = [quay],
            ImmutableListQuays = [quay],
            FrozenQuays = FrozenSet.Create(quay),
            QuaysByCode = new Dictionary<string, Quay> { ["Q1"] = quay },
            FrozenQuaysByCode = new Dictionary<string, Quay> { ["Q1"] = quay }.ToFrozenDictionary(
                StringComparer.OrdinalIgnoreCase
            ),
            ImmutableQuaysByCode = ImmutableDictionary
                .Create<string, Quay>(StringComparer.OrdinalIgnoreCase)
                .Add("Q1", quay),
            Tags = tags,
            MutableTags = tags,
            ImmutableTags = ["orange", "green"],
            FrozenTags = FrozenSet.Create("zone-a"),
            ZoneFares = new Dictionary<string, int> { ["ZoneA"] = 375 }.ToFrozenDictionary(
                StringComparer.OrdinalIgnoreCase
            ),
            Metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["operator"] = "STM",
            },
            Source = [quay],
        };

        var builder = new TransportNetworkHub.Builder(hub);

        // Promote every collection, and an element of each buildable one, by reading
        await Assert.That(builder.Quays![0].PublicCode).IsEqualTo("Q1");
        await Assert.That(builder.ArrayQuays![0].PublicCode).IsEqualTo("Q1");
        await Assert.That(builder.ImmutableQuays![0].PublicCode).IsEqualTo("Q1");
        await Assert.That(builder.NullableImmutableQuays![0].PublicCode).IsEqualTo("Q1");
        await Assert.That(builder.ImmutableListQuays![0].PublicCode).IsEqualTo("Q1");
        await Assert.That(builder.FrozenQuays![0].PublicCode).IsEqualTo("Q1");
        await Assert.That(builder.QuaysByCode!["Q1"].PublicCode).IsEqualTo("Q1");
        await Assert.That(builder.FrozenQuaysByCode!["q1"].PublicCode).IsEqualTo("Q1");
        await Assert.That(builder.ImmutableQuaysByCode!["q1"].PublicCode).IsEqualTo("Q1");
        await Assert.That(builder.Tags![0]).IsEqualTo("metro");
        await Assert.That(builder.MutableTags![0]).IsEqualTo("metro");
        await Assert.That(builder.ImmutableTags![0]).IsEqualTo("orange");
        await Assert.That(builder.FrozenTags!.Count).IsEqualTo(1);
        await Assert.That(builder.ZoneFares!["zonea"]).IsEqualTo(375);
        await Assert.That(builder.Metadata!["OPERATOR"]).IsEqualTo("STM");
        await Assert.That(builder.Source![0].PublicCode).IsEqualTo("Q1");

        await Assert.That(builder.Build()).IsSameReferenceAs(hub);

        // Change every collection
        builder
            .WithQuays(q => q.With(0, x => x.WithPublicCode("LIST")))
            .WithArrayQuays(q => q.With(0, x => x.WithPublicCode("ARR")))
            .WithImmutableQuays(q => q.With(0, x => x.WithPublicCode("IMM-ARR")))
            .WithNullableImmutableQuays(q => q.With(0, x => x.WithPublicCode("NULL-IMM-ARR")))
            .WithImmutableListQuays(q => q.With(0, x => x.WithPublicCode("IMM-LIST")))
            .WithFrozenQuays(q => q.With(0, x => x.WithPublicCode("FROZEN-SET")))
            .WithQuaysByCode(d => d.With("Q1", x => x.WithPublicCode("DICT")))
            .WithFrozenQuaysByCode(d => d.With("q1", x => x.WithPublicCode("FROZEN-DICT")))
            .WithImmutableQuaysByCode(d => d.With("q1", x => x.WithPublicCode("IMM-DICT")))
            .WithTags(t => t.With(0, "tramway"))
            .WithMutableTags(t => t.Add("night-bus"))
            .WithImmutableTags(t => t.Add("blue"))
            .WithFrozenTags(t => t.Add("zone-b"))
            .WithZoneFares(d => d.With("zonea", 400).With("ZoneB", 475))
            .WithMetadata(d => d.With("OPERATOR", "ARTM"));

        var built = builder.Build();

        await Assert.That(built).IsNotSameReferenceAs(hub);
        await Assert.That(built.Quays[0].PublicCode).IsEqualTo("LIST");
        await Assert.That(built.ArrayQuays![0].PublicCode).IsEqualTo("ARR");
        await Assert.That(built.ImmutableQuays[0].PublicCode).IsEqualTo("IMM-ARR");
        await Assert
            .That(built.NullableImmutableQuays!.Value[0].PublicCode)
            .IsEqualTo("NULL-IMM-ARR");
        await Assert.That(built.ImmutableListQuays![0].PublicCode).IsEqualTo("IMM-LIST");
        await Assert.That(built.FrozenQuays!.Single().PublicCode).IsEqualTo("FROZEN-SET");
        await Assert.That(built.QuaysByCode!["Q1"].PublicCode).IsEqualTo("DICT");
        await Assert.That(built.Tags!).IsEquivalentTo(["tramway", "accessible"]);
        await Assert.That(built.MutableTags!).IsEquivalentTo(["metro", "accessible", "night-bus"]);
        await Assert.That(built.ImmutableTags).IsEquivalentTo(["orange", "green", "blue"]);
        await Assert.That(built.FrozenTags!).IsEquivalentTo(["zone-a", "zone-b"]);

        // Dictionaries keep the comparer of the one they were promoted from
        await Assert.That(built.FrozenQuaysByCode!["Q1"].PublicCode).IsEqualTo("FROZEN-DICT");
        await Assert.That(built.FrozenQuaysByCode["q1"].PublicCode).IsEqualTo("FROZEN-DICT");
        await Assert.That(built.ImmutableQuaysByCode!["q1"].PublicCode).IsEqualTo("IMM-DICT");
        await Assert.That(built.ZoneFares!["ZONEA"]).IsEqualTo(400);
        await Assert.That(built.ZoneFares["zoneb"]).IsEqualTo(475);
        await Assert.That(built.Metadata!["operator"]).IsEqualTo("ARTM");

        // The collection that was not changed is the one the source has, and nothing leaked back
        await Assert.That(built.Source).IsSameReferenceAs(hub.Source);
        await Assert.That(quay.PublicCode).IsEqualTo("Q1");
        await Assert.That(tags).IsEquivalentTo(["metro", "accessible"]);
        await Assert.That(hub.ImmutableTags).IsEquivalentTo(["orange", "green"]);
        await Assert.That(hub.ZoneFares["ZoneA"]).IsEqualTo(375);

        // Changing one collection afterwards leaves the others as they were last built
        builder.WithTags(t => t.Add("express"));
        var rebuilt = builder.Build();

        await Assert.That(rebuilt.Tags!).IsEquivalentTo(["tramway", "accessible", "express"]);
        await Assert.That(rebuilt.Quays).IsSameReferenceAs(built.Quays);
        await Assert.That(rebuilt.ArrayQuays).IsSameReferenceAs(built.ArrayQuays);
        await Assert.That(rebuilt.ImmutableQuays == built.ImmutableQuays).IsTrue();
        await Assert.That(rebuilt.NullableImmutableQuays == built.NullableImmutableQuays).IsTrue();
        await Assert.That(rebuilt.ImmutableListQuays).IsSameReferenceAs(built.ImmutableListQuays);
        await Assert.That(rebuilt.FrozenQuays).IsSameReferenceAs(built.FrozenQuays);
        await Assert.That(rebuilt.QuaysByCode).IsSameReferenceAs(built.QuaysByCode);
        await Assert.That(rebuilt.FrozenQuaysByCode).IsSameReferenceAs(built.FrozenQuaysByCode);
        await Assert
            .That(rebuilt.ImmutableQuaysByCode)
            .IsSameReferenceAs(built.ImmutableQuaysByCode);
        await Assert.That(rebuilt.MutableTags).IsSameReferenceAs(built.MutableTags);
        await Assert.That(rebuilt.ImmutableTags == built.ImmutableTags).IsTrue();
        await Assert.That(rebuilt.FrozenTags).IsSameReferenceAs(built.FrozenTags);
        await Assert.That(rebuilt.ZoneFares).IsSameReferenceAs(built.ZoneFares);
        await Assert.That(rebuilt.Metadata).IsSameReferenceAs(built.Metadata);
    }

    [Test]
    public async Task Build_PrimitiveEnumOrStringSetToTheValueItAlreadyHas_IsNotAChange()
    {
        var activity = CreateVehicleActivity();
        var builder = new VehicleActivity.Builder(activity);

        builder
            .WithInCongestion(true)
            .WithDelaySeconds(120)
            .WithOdometer(48_213L)
            .WithLatitude(45.5017)
            .WithBearing(271.5)
            .WithOccupancy(0.4f)
            .WithDirection(DirectionTypeEnumeration.Outbound)
            .WithWheelchairAccess(LimitationStatusEnumeration.True);
        builder.DelaySeconds = activity.DelaySeconds;

        // Strings are compared by value: this one is equal, and another instance
        var sameVehicleRef = new string(activity.VehicleRef.AsSpan());
        await Assert.That(sameVehicleRef).IsNotSameReferenceAs(activity.VehicleRef);
        builder.VehicleRef = sameVehicleRef;

        await Assert.That(builder.Build()).IsSameReferenceAs(activity);

        // Each of them is a change as soon as the value differs, null included
        var changes = new (
            Action<VehicleActivity.Builder> Change,
            Func<VehicleActivity, bool> IsApplied
        )[]
        {
            (b => b.VehicleRef = "STM:Vehicle:29-072", a => a.VehicleRef == "STM:Vehicle:29-072"),
            (b => b.VehicleRef = "stm:vehicle:29-071", a => a.VehicleRef == "stm:vehicle:29-071"),
            (b => b.VehicleRef = null, a => a.VehicleRef is null),
            (b => b.InCongestion = false, a => !a.InCongestion),
            (b => b.DelaySeconds = 150, a => a.DelaySeconds == 150),
            (b => b.Odometer = 48_214L, a => a.Odometer == 48_214L),
            (b => b.Odometer = null, a => a.Odometer is null),
            (b => b.Latitude = 45.5018, a => a.Latitude == 45.5018),
            (b => b.Bearing = 90.0, a => a.Bearing == 90.0),
            (b => b.Bearing = null, a => a.Bearing is null),
            (b => b.Occupancy = 0.5f, a => a.Occupancy == 0.5f),
            (
                b => b.Direction = DirectionTypeEnumeration.Inbound,
                a => a.Direction == DirectionTypeEnumeration.Inbound
            ),
            (
                b => b.WheelchairAccess = LimitationStatusEnumeration.False,
                a => a.WheelchairAccess == LimitationStatusEnumeration.False
            ),
            (b => b.WheelchairAccess = null, a => a.WheelchairAccess is null),
        };

        foreach (var (change, isApplied) in changes)
        {
            var changed = new VehicleActivity.Builder(activity);
            change(changed);
            var built = changed.Build();

            await Assert.That(built).IsNotSameReferenceAs(activity);
            await Assert.That(isApplied(built)).IsTrue();
            await Assert.That(built.Operator).IsSameReferenceAs(activity.Operator);
        }

        // From null to a value as well
        var cleared = new VehicleActivity.Builder(activity) { Odometer = null }.Build();
        var restored = new VehicleActivity.Builder(cleared);
        restored.Odometer = null;
        await Assert.That(restored.Build()).IsSameReferenceAs(cleared);
        restored.Odometer = 0L;
        await Assert.That(restored.Build().Odometer).IsEqualTo(0L);
    }

    [Test]
    public async Task Build_FloatingPointProperties_AreComparedByTheirBits()
    {
        var activity = new VehicleActivity
        {
            Latitude = 0.0,
            Bearing = Double.NaN,
            Occupancy = Single.NaN,
        };
        var builder = new VehicleActivity.Builder(activity);

        // NaN is the value it already has, although NaN != NaN
        builder.WithLatitude(0.0).WithBearing(Double.NaN).WithOccupancy(Single.NaN);

        await Assert.That(builder.Build()).IsSameReferenceAs(activity);

        // Negative zero is another value, although 0.0 == -0.0
        builder.Latitude = -0.0;
        var built = builder.Build();

        await Assert.That(built).IsNotSameReferenceAs(activity);
        await Assert.That(Double.IsNegative(built.Latitude)).IsTrue();
        await Assert.That(Double.IsNegative(activity.Latitude)).IsFalse();
    }

    [Test]
    public async Task Build_PropertySetToAnotherVersionOfAnEntityThatComparesById_IsAChange()
    {
        var activity = CreateVehicleActivity();
        var builder = new VehicleActivity.Builder(activity);

        var renamed = new OperatorVersion("STM:Operator:1", "STM");
        await Assert.That(renamed.Equals(activity.Operator)).IsTrue();

        builder.Operator = renamed;
        var built = builder.Build();

        await Assert.That(built).IsNotSameReferenceAs(activity);
        await Assert.That(built.Operator).IsSameReferenceAs(renamed);
        await Assert.That(built.Operator!.Name).IsEqualTo("STM");
        await Assert.That(activity.Operator!.Name).IsEqualTo("Société de transport de Montréal");
    }

    [Test]
    public async Task Build_GroupThatTwoBranchesOfTheModelShare_IsBuiltOnBothAndReadThroughItsInterface()
    {
        // A stop place is a site and a quay is a component of one, yet the schema gives both the
        // same group of properties
        var stop = new StopPlace.Builder()
            .WithId("STM:StopPlace:Lionel-Groulx")
            .WithName(new MultilingualString("Station Lionel-Groulx", "fr-CA"))
            .WithTransportMode(AllPublicTransportModesEnumeration.Metro)
            .WithQuays(quays =>
                quays
                    .Add(q =>
                        q.WithId("STM:Quay:LG-1")
                            .WithName(new MultilingualString("Quai 1", "fr-CA"))
                            .WithTransportMode(AllPublicTransportModesEnumeration.Metro)
                    )
                    .Add(q =>
                        q.WithId("STM:Quay:LG-Bus")
                            .WithName(new MultilingualString("Terminus", "fr-CA"))
                            .WithTransportMode(AllPublicTransportModesEnumeration.Bus)
                    )
            )
            .Build();

        IStopPlaceComponentPropertyGroup[] components = [stop, .. stop.Quays];

        await Assert
            .That(components.Select(component => component.TransportMode))
            .IsEquivalentTo(
                new AllPublicTransportModesEnumeration?[]
                {
                    AllPublicTransportModesEnumeration.Metro,
                    AllPublicTransportModesEnumeration.Metro,
                    AllPublicTransportModesEnumeration.Bus,
                }
            );
    }

    private static VehicleActivity CreateVehicleActivity()
    {
        return new VehicleActivity
        {
            Operator = new OperatorVersion("STM:Operator:1", "Société de transport de Montréal"),
            VehicleRef = "STM:Vehicle:29-071",
            InCongestion = true,
            DelaySeconds = 120,
            Odometer = 48_213L,
            Latitude = 45.5017,
            Bearing = 271.5,
            Occupancy = 0.4f,
            Direction = DirectionTypeEnumeration.Outbound,
            WheelchairAccess = LimitationStatusEnumeration.True,
        };
    }

    private static Line CreateLine()
    {
        return new Line
        {
            Id = "STM:Line:2",
            Version = "2026.12",
            Name = new MultilingualString("Ligne 2 - Orange", "fr-CA"),
            TransportMode = AllPublicTransportModesEnumeration.Metro,
            PublicCode = "2",
            Monitored = true,
            Presentation = new PresentationStructure { Colour = "EF8122", TextColour = "FFFFFF" },
            ContactDetails = new ContactStructure { Email = "info@stm.info" },
            AccessibilityAssessment = new AccessibilityAssessment
            {
                Id = "STM:AccessibilityAssessment:2",
                MobilityImpairedAccess = LimitationStatusEnumeration.True,
                Limitation = new AccessibilityLimitation
                {
                    Id = "STM:AccessibilityLimitation:2",
                    WheelchairAccess = LimitationStatusEnumeration.True,
                    StepFreeAccess = LimitationStatusEnumeration.True,
                },
            },
        };
    }

    private static StopPlace CreateStopPlace()
    {
        return new StopPlace
        {
            Id = "STM:StopPlace:Snowdon",
            Name = new MultilingualString("Station Snowdon", "fr-CA"),
            StopPlaceType = StopTypeEnumeration.MetroStation,
            Presentation = new PresentationStructure { Colour = "EF8122" },
            Quays = [CreateQuay("0", "Q0"), CreateQuay("1", "Q1")],
        };
    }

    private static Quay CreateQuay(string id, string publicCode)
    {
        return new Quay
        {
            Id = $"STM:Quay:{id}",
            Name = new MultilingualString($"Quai {id}", "fr-CA"),
            PublicCode = publicCode,
        };
    }

    private static object? UnwrapSlot(object slot)
    {
        return slot.GetType().GetProperty("Value")!.GetValue(slot);
    }
}

// Compares by identity, as entities often do: two versions of one operator are equal.
public sealed class OperatorVersion(string id, string name)
{
    public string Id { get; } = id;

    public string Name { get; } = name;

    public override bool Equals(object? obj)
    {
        return obj is OperatorVersion other
            && String.Equals(Id, other.Id, StringComparison.Ordinal);
    }

    public override int GetHashCode()
    {
        return Id.GetHashCode(StringComparison.Ordinal);
    }
}

public partial class VehicleActivity
{
    public OperatorVersion? Operator { get; init; }

    public string? VehicleRef { get; init; }

    public bool InCongestion { get; init; }

    public int DelaySeconds { get; init; }

    public long? Odometer { get; init; }

    public double Latitude { get; init; }

    public double? Bearing { get; init; }

    public float Occupancy { get; init; }

    public DirectionTypeEnumeration Direction { get; init; }

    public LimitationStatusEnumeration? WheelchairAccess { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}
