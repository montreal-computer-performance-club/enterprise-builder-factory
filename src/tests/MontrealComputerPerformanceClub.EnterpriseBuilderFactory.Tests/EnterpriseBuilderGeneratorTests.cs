using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;
using MontrealComputerPerformanceClub.Transmodel.Netex;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Tests;

public class EnterpriseBuilderGeneratorTests
{
    [Test]
    public async Task LineBuilder_FluentMethodsAndMutableProperties_PopulateDeclaredAndInheritedMembers()
    {
        var created = new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.FromHours(-5));

        var builder = new Line.Builder()
            .WithId("STM:Line:2")
            .WithVersion("2026.12")
            .WithCreated(created)
            .WithDataSourceRef("STM:DataSource:GTFS")
            .WithName(new MultilingualString("Ligne 2 - Orange", "fr-CA"))
            .WithShortName(new MultilingualString("Orange", "fr-CA"))
            .WithTransportMode(AllPublicTransportModesEnumeration.Metro)
            .WithPublicCode("2")
            .WithAuthorityRef("ARTM:Authority:1")
            .WithOperatorRef("STM:Operator:1")
            .WithLineType(LineTypeEnumeration.Urban)
            .WithMonitored(true)
            .WithRestrictedLine(false)
            .WithPresentation(
                new PresentationStructure { Colour = "EF8122", TextColour = "FFFFFF" }
            );

        await Assert.That(builder.Id).IsEqualTo("STM:Line:2");
        await Assert.That(builder.Version).IsEqualTo("2026.12");
        await Assert.That(builder.Created).IsEqualTo(created);
        await Assert.That(builder.DataSourceRef).IsEqualTo("STM:DataSource:GTFS");
        await Assert
            .That(builder.Name)
            .IsEqualTo(new MultilingualString("Ligne 2 - Orange", "fr-CA"));
        await Assert
            .That(builder.TransportMode)
            .IsEqualTo(AllPublicTransportModesEnumeration.Metro);
        await Assert.That(builder.PublicCode).IsEqualTo("2");
        await Assert.That(builder.LineType).IsEqualTo(LineTypeEnumeration.Urban);
        await Assert.That(builder.Monitored).IsTrue();
        await Assert.That(builder.RestrictedLine).IsFalse();
        await Assert.That(builder.Presentation?.Colour).IsEqualTo("EF8122");

        // Mutable setter double can also be mutated directly and cleared for reference types
        builder.PublicCode = "2-ORANGE";
        builder.Name = null;
        await Assert.That(builder.PublicCode).IsEqualTo("2-ORANGE");
        await Assert.That(builder.Name).IsNull();
    }

    [Test]
    public async Task NestedBuilders_InitializerAndAutoInstantiatingWithDelegates_WorkAcrossMultipleLevels()
    {
        // 1. Object initializer expression syntax with target-typed new()
        var stopBuilder = new StopPlace.Builder
        {
            Id = "STM:StopPlace:Berri-UQAM",
            Name = new MultilingualString("Station Berri-UQAM", "fr-CA"),
            Presentation = new()
            {
                Colour = "EF8122",
                TextColour = "FFFFFF",
                ColourSystem = "RGB",
            },
            AccessibilityAssessment = new()
            {
                Id = "STM:AccessibilityAssessment:Berri",
                MobilityImpairedAccess = LimitationStatusEnumeration.True,
                Limitation = new()
                {
                    Id = "STM:AccessibilityLimitation:Berri",
                    WheelchairAccess = LimitationStatusEnumeration.True,
                    StepFreeAccess = LimitationStatusEnumeration.True,
                    LiftFreeAccess = LimitationStatusEnumeration.True,
                },
            },
        };

        await Assert.That(stopBuilder.Presentation?.Colour).IsEqualTo("EF8122");
        await Assert
            .That(stopBuilder.AccessibilityAssessment?.Limitation?.LiftFreeAccess)
            .IsEqualTo(LimitationStatusEnumeration.True);

        // 2. Auto-instantiating With*(Action<TBuilder>) fluent chaining on an empty builder (2 levels deep)
        var lineBuilder = new Line.Builder().WithId("STM:Line:1");
        await Assert.That(lineBuilder.Presentation).IsNull();
        await Assert.That(lineBuilder.AccessibilityAssessment).IsNull();

        lineBuilder
            .WithPresentation(p => p.WithColour("009EE0").WithTextColour("FFFFFF"))
            .WithContactDetails(c => c.WithPhone("+1-514-786-4636").WithEmail("info@stm.info"))
            .WithAccessibilityAssessment(a =>
                a.WithId("STM:AccessibilityAssessment:Line1")
                    .WithMobilityImpairedAccess(LimitationStatusEnumeration.Partial)
                    .WithLimitation(l =>
                        l.WithId("STM:AccessibilityLimitation:Line1")
                            .WithWheelchairAccess(LimitationStatusEnumeration.Partial)
                            .WithEscalatorFreeAccess(LimitationStatusEnumeration.False)
                    )
            );

        await Assert.That(lineBuilder.Presentation?.Colour).IsEqualTo("009EE0");
        await Assert.That(lineBuilder.Presentation?.TextColour).IsEqualTo("FFFFFF");
        await Assert.That(lineBuilder.ContactDetails?.Phone).IsEqualTo("+1-514-786-4636");
        await Assert
            .That(lineBuilder.AccessibilityAssessment?.MobilityImpairedAccess)
            .IsEqualTo(LimitationStatusEnumeration.Partial);
        await Assert
            .That(lineBuilder.AccessibilityAssessment?.Limitation?.WheelchairAccess)
            .IsEqualTo(LimitationStatusEnumeration.Partial);

        // 3. Clearing via With*(null) resolves without overload ambiguity and resets slot to null
        lineBuilder.WithPresentation(null);
        await Assert.That(lineBuilder.Presentation).IsNull();

        // 4. Null configure delegate throws before auto-instantiating the slot
        await Assert
            .That(() => lineBuilder.WithPresentation((Action<PresentationStructure.Builder>)null!))
            .Throws<ArgumentNullException>()
            .WithParameterName("configure");
        await Assert.That(lineBuilder.Presentation).IsNull();
    }

    [Test]
    public async Task NestedBuilders_UnionCopyOnWrite_SharesSingleObjectSlotAndPromotesLazily()
    {
        var originalPresentation = new PresentationStructure
        {
            Colour = "EF8122",
            TextColour = "FFFFFF",
            ColourSystem = "Pantone",
        };
        var originalLimitation = new AccessibilityLimitation
        {
            Id = "STM:Limitation:1",
            WheelchairAccess = LimitationStatusEnumeration.True,
            StepFreeAccess = LimitationStatusEnumeration.True,
            EscalatorFreeAccess = LimitationStatusEnumeration.False,
            LiftFreeAccess = LimitationStatusEnumeration.True,
        };
        var originalAssessment = new AccessibilityAssessment
        {
            Id = "STM:Assessment:1",
            Version = "1",
            MobilityImpairedAccess = LimitationStatusEnumeration.True,
            Limitation = originalLimitation,
        };

        var existingLine = new Line
        {
            Id = "STM:Line:2",
            Name = new MultilingualString("Ligne 2 - Orange", "fr-CA"),
            Presentation = originalPresentation,
            AccessibilityAssessment = originalAssessment,
        };

        var builder = new Line.Builder(existingLine);

        var presentationField = typeof(Line.Builder).GetField(
            "_presentation",
            BindingFlags.NonPublic | BindingFlags.Instance
        )!;
        var assessmentField = typeof(Line.Builder).GetField(
            "_accessibilityAssessment",
            BindingFlags.NonPublic | BindingFlags.Instance
        )!;

        // Union backing struct stores a single object? slot in memory
        var slotInstanceFields = presentationField.FieldType.GetFields(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
        );
        var singleBackingSlot = await Assert.That(slotInstanceFields).HasSingleItem();
        await Assert.That(singleBackingSlot.FieldType).IsEqualTo(typeof(object));

        // Before promotion, the union slots hold the untouched immutable NeTEx instances directly (zero builder allocations)
        await Assert
            .That(GetUnionSlotValue(presentationField, builder))
            .IsSameReferenceAs(originalPresentation);
        await Assert
            .That(GetUnionSlotValue(assessmentField, builder))
            .IsSameReferenceAs(originalAssessment);

        // Mutating Presentation via WithPresentation(Action<...>) promotes _presentation once, preserving untouched fields
        builder.WithPresentation(p => p.WithTextColour("000000"));

        await Assert
            .That(GetUnionSlotValue(presentationField, builder))
            .IsTypeOf<PresentationStructure.Builder>();
        await Assert.That(builder.Presentation?.Colour).IsEqualTo("EF8122");
        await Assert.That(builder.Presentation?.ColourSystem).IsEqualTo("Pantone");
        await Assert.That(builder.Presentation?.TextColour).IsEqualTo("000000");
        await Assert.That(originalPresentation.TextColour).IsEqualTo("FFFFFF");

        // Untouched sibling slot (_accessibilityAssessment) STILL holds the original immutable object
        await Assert
            .That(GetUnionSlotValue(assessmentField, builder))
            .IsSameReferenceAs(originalAssessment);

        // Promoting outer AccessibilityAssessment keeps its inner _limitation slot unpromoted until Limitation is accessed!
        builder.WithAccessibilityAssessment(a => a.WithVersion("2"));
        var assessmentBuilder = builder.AccessibilityAssessment!;
        var limitationField = typeof(AccessibilityAssessment.Builder).GetField(
            "_limitation",
            BindingFlags.NonPublic | BindingFlags.Instance
        )!;
        await Assert
            .That(GetUnionSlotValue(limitationField, assessmentBuilder))
            .IsSameReferenceAs(originalLimitation);

        // Reading assessmentBuilder.Limitation promotes the second level on demand, preserving value-type enum fields
        var limitationBuilder = assessmentBuilder.Limitation!;
        await Assert
            .That(limitationBuilder.WheelchairAccess)
            .IsEqualTo(LimitationStatusEnumeration.True);
        await Assert
            .That(limitationBuilder.EscalatorFreeAccess)
            .IsEqualTo(LimitationStatusEnumeration.False);
        await Assert
            .That(GetUnionSlotValue(limitationField, assessmentBuilder))
            .IsSameReferenceAs(limitationBuilder);
    }

    [Test]
    public async Task CopyConstructor_FromExistingNetexStopPlaceAndServiceJourney_CopiesAllDeclaredAndInheritedValues()
    {
        var created = new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.FromHours(-4));
        var updated = new DateTimeOffset(2026, 12, 9, 12, 30, 0, TimeSpan.FromHours(-5));

        var quay1 = new Quay
        {
            Id = "STM:Quay:Berri-Orange-Montmorency",
            Version = "1",
            Name = new MultilingualString("Quai direction Montmorency", "fr-CA"),
            PublicCode = "Q1",
            CompassBearing = 330.5f,
        };

        var existingStopPlace = new StopPlace
        {
            Id = "STM:StopPlace:Berri-UQAM",
            Version = "3",
            Created = created,
            DataSourceRef = "STM:DataSource:IFOPT",
            ResponsibilitySetRef = "STM:ResponsibilitySet:Stations",
            Name = new MultilingualString("Station Berri-UQAM", "fr-CA"),
            ShortName = new MultilingualString("Berri-UQAM", "fr-CA"),
            CrossRoad = new MultilingualString("Rue Sainte-Catherine Est", "fr-CA"),
            Presentation = new PresentationStructure { Colour = "EF8122" },
            TopographicPlaceRef = "QC:TopographicPlace:Montreal",
            SiteType = SiteTypeEnumeration.Transport,
            AtCentre = true,
            PublicCode = "BERRI",
            StopPlaceType = StopTypeEnumeration.MetroStation,
            BorderCrossing = false,
            Weighting = InterchangeWeightingEnumeration.PreferredInterchange,
            Quays = [quay1],
        };

        var builder = new StopPlace.Builder(existingStopPlace)
            .WithVersion("4")
            .WithChanged(updated);

        // Unmodified values copied from existing StopPlace (across entire base hierarchy)
        await Assert.That(builder.Id).IsEqualTo("STM:StopPlace:Berri-UQAM");
        await Assert.That(builder.Created).IsEqualTo(created);
        await Assert.That(builder.DataSourceRef).IsEqualTo("STM:DataSource:IFOPT");
        await Assert.That(builder.ResponsibilitySetRef).IsEqualTo("STM:ResponsibilitySet:Stations");
        await Assert.That(builder.Name).IsEqualTo(existingStopPlace.Name);
        await Assert.That(builder.ShortName).IsEqualTo(existingStopPlace.ShortName);
        await Assert.That(builder.CrossRoad).IsEqualTo(existingStopPlace.CrossRoad);
        await Assert.That(builder.Presentation?.Colour).IsEqualTo("EF8122");
        await Assert.That(builder.TopographicPlaceRef).IsEqualTo("QC:TopographicPlace:Montreal");
        await Assert.That(builder.SiteType).IsEqualTo(SiteTypeEnumeration.Transport);
        await Assert.That(builder.AtCentre).IsTrue();
        await Assert.That(builder.PublicCode).IsEqualTo("BERRI");
        await Assert.That(builder.StopPlaceType).IsEqualTo(StopTypeEnumeration.MetroStation);
        await Assert.That(builder.BorderCrossing).IsFalse();
        await Assert
            .That(builder.Weighting)
            .IsEqualTo(InterchangeWeightingEnumeration.PreferredInterchange);
        var quaysField = typeof(StopPlace.Builder).GetField(
            "_quays",
            BindingFlags.NonPublic | BindingFlags.Instance
        )!;
        await Assert
            .That(GetUnionSlotValue(quaysField, builder))
            .IsSameReferenceAs(existingStopPlace.Quays);
        await Assert.That(builder.Quays!.Count).IsEqualTo(1);
        await Assert.That(builder.Quays[0].Id).IsEqualTo("STM:Quay:Berri-Orange-Montmorency");
        await Assert.That(builder.Quays[0].CompassBearing).IsEqualTo(330.5f);

        // Mutated values reflect fluent overrides while leaving original immutable model untouched
        await Assert.That(builder.Version).IsEqualTo("4");
        await Assert.That(builder.Changed).IsEqualTo(updated);
        await Assert.That(existingStopPlace.Version).IsEqualTo("3");
        await Assert.That(existingStopPlace.Changed).IsNull();

        // Value-type heavy ServiceJourney copy constructor check
        var journey = new ServiceJourney
        {
            Id = "EXO:ServiceJourney:SH-804",
            Version = "1",
            DepartureTime = new TimeOnly(7, 42),
            JourneyDuration = TimeSpan.FromMinutes(53),
            DepartureDayOffset = 0,
            LineRef = "EXO:Line:13-MontSaintHilaire",
            OperatorRef = "EXO:Operator:1",
            DirectionType = DirectionTypeEnumeration.Inbound,
        };

        var journeyBuilder = new ServiceJourney.Builder(journey).WithDepartureTime(
            new TimeOnly(7, 45)
        );
        await Assert.That(journeyBuilder.Id).IsEqualTo("EXO:ServiceJourney:SH-804");
        await Assert.That(journeyBuilder.DepartureTime).IsEqualTo(new TimeOnly(7, 45));
        await Assert.That(journeyBuilder.JourneyDuration).IsEqualTo(TimeSpan.FromMinutes(53));
        await Assert.That(journeyBuilder.LineRef).IsEqualTo("EXO:Line:13-MontSaintHilaire");
        await Assert.That(journeyBuilder.DirectionType).IsEqualTo(DirectionTypeEnumeration.Inbound);
    }

    [Test]
    public async Task CopyConstructor_NullSource_ThrowsArgumentNullException()
    {
        await Assert
            .That(() => new Line.Builder(null!))
            .Throws<ArgumentNullException>()
            .WithParameterName("source");
    }

    [Test]
    public async Task StopPlaceBuilder_MultiLevelNetexHierarchy_IncludesAllBaseGetInitPropertiesAndExcludesGetOnly()
    {
        var builder = new StopPlace.Builder()
            .WithId("STM:StopPlace:Berri-UQAM")
            .WithVersion("1")
            .WithResponsibilitySetRef("STM:ResponsibilitySet:Stations")
            .WithName(new MultilingualString("Station Berri-UQAM", "fr-CA"))
            .WithCrossRoad(new MultilingualString("Rue Sainte-Catherine Est", "fr-CA"))
            .WithTopographicPlaceRef("QC:TopographicPlace:Montreal")
            .WithSiteType(SiteTypeEnumeration.Transport)
            .WithAtCentre(true)
            .WithPublicCode("BERRI")
            .WithStopPlaceType(StopTypeEnumeration.MetroStation)
            .WithBorderCrossing(false)
            .WithWeighting(InterchangeWeightingEnumeration.PreferredInterchange)
            .WithQuays([]);

        await Assert.That(builder.Id).IsEqualTo("STM:StopPlace:Berri-UQAM");
        await Assert.That(builder.ResponsibilitySetRef).IsEqualTo("STM:ResponsibilitySet:Stations");
        await Assert.That(builder.CrossRoad?.Value).IsEqualTo("Rue Sainte-Catherine Est");
        await Assert.That(builder.TopographicPlaceRef).IsEqualTo("QC:TopographicPlace:Montreal");
        await Assert.That(builder.AtCentre).IsTrue();
        await Assert.That(builder.StopPlaceType).IsEqualTo(StopTypeEnumeration.MetroStation);
        await Assert
            .That(builder.Weighting)
            .IsEqualTo(InterchangeWeightingEnumeration.PreferredInterchange);
        await Assert.That(builder.Quays).IsNotNull();

        // Computed get-only properties (EntityStructure.NameOfClass, Line.HasPresentation) are not mirrored
        await Assert.That(typeof(StopPlace.Builder).GetProperty("NameOfClass")).IsNull();
        await Assert.That(typeof(Line.Builder).GetProperty("HasPresentation")).IsNull();
    }

    [Test]
    public async Task BuilderNullability_MakesReferenceTypesNullableAndKeepsValueTypesNonNullable()
    {
        var nullabilityContext = new NullabilityInfoContext();

        // Required and non-nullable reference types on Line / StopPlace become Nullable on Builder
        var nameProp = typeof(Line.Builder).GetProperty(nameof(Line.Name))!;
        var quaysProp = typeof(StopPlace.Builder).GetProperty(nameof(StopPlace.Quays))!;
        await Assert
            .That(nullabilityContext.Create(nameProp).ReadState)
            .IsEqualTo(NullabilityState.Nullable);
        await Assert
            .That(nullabilityContext.Create(quaysProp).ReadState)
            .IsEqualTo(NullabilityState.Nullable);

        // Nested buildable type property exposes T.Builder? (nullable)
        var presentationProp = typeof(Line.Builder).GetProperty(nameof(Line.Presentation))!;
        await Assert
            .That(presentationProp.PropertyType)
            .IsEqualTo(typeof(PresentationStructure.Builder));
        await Assert
            .That(nullabilityContext.Create(presentationProp).ReadState)
            .IsEqualTo(NullabilityState.Nullable);

        // Non-nullable value types remain non-nullable (not Nullable<T>)
        var timestampProp = typeof(PublicationDelivery.Builder).GetProperty(
            nameof(PublicationDelivery.PublicationTimestamp)
        )!;
        var dayOffsetProp = typeof(TimetabledPassingTime.Builder).GetProperty(
            nameof(TimetabledPassingTime.DepartureDayOffset)
        )!;
        var restrictedLineProp = typeof(Line.Builder).GetProperty(nameof(Line.RestrictedLine))!;
        var mobilityProp = typeof(AccessibilityAssessment.Builder).GetProperty(
            nameof(AccessibilityAssessment.MobilityImpairedAccess)
        )!;
        await Assert.That(timestampProp.PropertyType).IsEqualTo(typeof(DateTimeOffset));
        await Assert.That(dayOffsetProp.PropertyType).IsEqualTo(typeof(int));
        await Assert.That(restrictedLineProp.PropertyType).IsEqualTo(typeof(bool));
        await Assert.That(mobilityProp.PropertyType).IsEqualTo(typeof(LimitationStatusEnumeration));

        // Already-nullable value types remain Nullable<T>
        var durationProp = typeof(ServiceJourney.Builder).GetProperty(
            nameof(ServiceJourney.JourneyDuration)
        )!;
        var departureTimeProp = typeof(ServiceJourney.Builder).GetProperty(
            nameof(ServiceJourney.DepartureTime)
        )!;
        var directionTypeProp = typeof(ServiceJourney.Builder).GetProperty(
            nameof(ServiceJourney.DirectionType)
        )!;
        await Assert.That(durationProp.PropertyType).IsEqualTo(typeof(TimeSpan?));
        await Assert.That(departureTimeProp.PropertyType).IsEqualTo(typeof(TimeOnly?));
        await Assert
            .That(directionTypeProp.PropertyType)
            .IsEqualTo(typeof(DirectionTypeEnumeration?));
    }

    [Test]
    public async Task DriverOutput_NetexDestinationDisplayWithNestedPresentation_EmitsUnionSlotAndOverloads(
        CancellationToken cancellationToken
    )
    {
        const string source = """
            using System;
            using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

            namespace Netex.NetworkDescription;

            public sealed record MultilingualString(string Value, string? Lang = null);

            public partial class PresentationStructure
            {
                public string? Colour { get; init; }

                [EnterpriseBuilder]
                public partial class Builder;
            }

            public partial class DestinationDisplay
            {
                public required string Id { get; init; }
                public required MultilingualString FrontText { get; init; }
                public PresentationStructure? Presentation { get; init; }

                [EnterpriseBuilder]
                public partial class Builder;
            }
            """;

        var (outputCompilation, runResult) = RunGenerator(source, cancellationToken);

        await Assert.That(runResult.Diagnostics).IsEmpty();
        await Assert
            .That(
                outputCompilation
                    .GetDiagnostics(cancellationToken)
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
            )
            .IsEmpty();

        var builderTrees = runResult
            .GeneratedTrees.Where(t =>
                t.FilePath.EndsWith(
                    "Netex.NetworkDescription.DestinationDisplay.Builder.g.cs",
                    StringComparison.Ordinal
                )
            )
            .ToArray();

        var generated = await Assert.That(builderTrees).HasSingleItem();

        const string expected = """
            // <auto-generated/>
            #nullable enable

            namespace Netex.NetworkDescription
            {
                partial class DestinationDisplay
                {
                    partial class Builder
                        : global::MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure.IEnterpriseBuilder<
                            global::Netex.NetworkDescription.DestinationDisplay,
                            global::Netex.NetworkDescription.DestinationDisplay.Builder
                        >
                    {
                        private global::MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure.BuilderSlot<
                            global::Netex.NetworkDescription.PresentationStructure,
                            global::Netex.NetworkDescription.PresentationStructure.Builder
                        > _presentation;

                        // The model this builder is known to equal as long as its nested builders are unchanged:
                        // the one it was created from, or the last one it built. Setting a property clears it.
                        private global::Netex.NetworkDescription.DestinationDisplay? _snapshot;

                        public Builder() { }

                        public Builder(
                            global::Netex.NetworkDescription.DestinationDisplay source
                        )
                        {
                            if (source is null)
                            {
                                throw new global::System.ArgumentNullException(nameof(source));
                            }

                            Id = source.Id;
                            FrontText = source.FrontText;
                            _presentation = source.Presentation;

                            _snapshot = source;
                        }

                        public string? Id
                        {
                            get;
                            set
                            {
                                if (field != value)
                                {
                                    field = value;
                                    _snapshot = null;
                                }
                            }
                        }

                        public global::Netex.NetworkDescription.MultilingualString? FrontText
                        {
                            get;
                            set
                            {
                                field = value;
                                _snapshot = null;
                            }
                        }

                        public global::Netex.NetworkDescription.PresentationStructure.Builder? Presentation
                        {
                            get =>
                                global::MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure.BuilderSlot.GetOrPromote(
                                    ref _presentation
                                );
                            set => _presentation = value;
                        }

                        public Builder WithId(
                            string? id
                        )
                        {
                            Id = id;
                            return this;
                        }

                        public Builder WithFrontText(
                            global::Netex.NetworkDescription.MultilingualString? frontText
                        )
                        {
                            FrontText = frontText;
                            return this;
                        }

                        [global::System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
                        public Builder WithPresentation(
                            global::Netex.NetworkDescription.PresentationStructure.Builder? presentation
                        )
                        {
                            _presentation = presentation;
                            return this;
                        }

                        public Builder WithPresentation(
                            global::Netex.NetworkDescription.PresentationStructure? presentation
                        )
                        {
                            _presentation = presentation;
                            return this;
                        }

                        public Builder WithPresentation(
                            global::System.Action<global::Netex.NetworkDescription.PresentationStructure.Builder> configure
                        )
                        {
                            if (configure is null)
                            {
                                throw new global::System.ArgumentNullException(nameof(configure));
                            }

                            configure(
                                global::MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure.BuilderSlot.GetOrInitialize(
                                    ref _presentation
                                )
                            );
                            return this;
                        }

                        public global::Netex.NetworkDescription.DestinationDisplay Build()
                        {
                            var presentation =
                                global::MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure.BuilderSlot.Build(
                                    _presentation
                                );

                            if (
                                _snapshot is not null
                                && global::System.Object.ReferenceEquals(
                                    presentation,
                                    _snapshot.Presentation
                                )
                            )
                            {
                                return _snapshot;
                            }

                            _snapshot =
                                new global::Netex.NetworkDescription.DestinationDisplay
                                {
                                    Id = this.Id
                                        ?? throw new global::System.InvalidOperationException(
                                            "DestinationDisplay.Id must be set before calling Build()."
                                        ),
                                    FrontText = this.FrontText
                                        ?? throw new global::System.InvalidOperationException(
                                            "DestinationDisplay.FrontText must be set before calling Build()."
                                        ),
                                    Presentation = presentation,
                                };
                            return _snapshot;
                        }

                        static Builder global::MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure.IEnterpriseBuilder<
                            global::Netex.NetworkDescription.DestinationDisplay,
                            global::Netex.NetworkDescription.DestinationDisplay.Builder
                        >.Create()
                        {
                            return new Builder();
                        }

                        static Builder global::MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure.IEnterpriseBuilder<
                            global::Netex.NetworkDescription.DestinationDisplay,
                            global::Netex.NetworkDescription.DestinationDisplay.Builder
                        >.Create(
                            global::Netex.NetworkDescription.DestinationDisplay source
                        )
                        {
                            return new Builder(source);
                        }
                    }
                }
            }

            """;

        await Assert
            .That(NormalizeNewLines(generated.GetText(cancellationToken).ToString()))
            .IsEqualTo(NormalizeNewLines(expected));
    }

    [Test]
    public async Task GlobalNamespaceAndGenericEnclosingPartialClass_EmitsValidPartial(
        CancellationToken cancellationToken
    )
    {
        const string source = """
            using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

            public partial class DataFrame<TEntity>
            {
                public required string Id { get; init; }
                public required TEntity Payload { get; init; }

                [EnterpriseBuilder]
                public partial class Builder;
            }
            """;

        var (outputCompilation, runResult) = RunGenerator(source, cancellationToken);

        await Assert.That(runResult.Diagnostics).IsEmpty();
        await Assert
            .That(
                outputCompilation
                    .GetDiagnostics(cancellationToken)
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
            )
            .IsEmpty();

        var matchingTrees = runResult
            .GeneratedTrees.Where(t =>
                t.FilePath.EndsWith("DataFrame_1.Builder.g.cs", StringComparison.Ordinal)
            )
            .ToArray();

        var generated = await Assert.That(matchingTrees).HasSingleItem();

        const string expected = """
            // <auto-generated/>
            #nullable enable

            partial class DataFrame<TEntity>
            {
                partial class Builder
                    : global::MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure.IEnterpriseBuilder<
                        global::DataFrame<TEntity>,
                        global::DataFrame<TEntity>.Builder
                    >
                {
                    // The model this builder is known to equal as long as its nested builders are unchanged:
                    // the one it was created from, or the last one it built. Setting a property clears it.
                    private global::DataFrame<TEntity>? _snapshot;

                    public Builder() { }

                    public Builder(
                        global::DataFrame<TEntity> source
                    )
                    {
                        if (source is null)
                        {
                            throw new global::System.ArgumentNullException(nameof(source));
                        }

                        Id = source.Id;
                        Payload = source.Payload;

                        _snapshot = source;
                    }

                    public string? Id
                    {
                        get;
                        set
                        {
                            if (field != value)
                            {
                                field = value;
                                _snapshot = null;
                            }
                        }
                    }

                    public TEntity? Payload
                    {
                        get;
                        set
                        {
                            field = value;
                            _snapshot = null;
                        }
                    }

                    public Builder WithId(
                        string? id
                    )
                    {
                        Id = id;
                        return this;
                    }

                    public Builder WithPayload(
                        TEntity? payload
                    )
                    {
                        Payload = payload;
                        return this;
                    }

                    public global::DataFrame<TEntity> Build()
                    {
                        if (_snapshot is not null)
                        {
                            return _snapshot;
                        }

                        _snapshot =
                            new global::DataFrame<TEntity>
                            {
                                Id = this.Id
                                    ?? throw new global::System.InvalidOperationException(
                                        "DataFrame.Id must be set before calling Build()."
                                    ),
                                Payload = this.Payload!,
                            };
                        return _snapshot;
                    }

                    static Builder global::MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure.IEnterpriseBuilder<
                        global::DataFrame<TEntity>,
                        global::DataFrame<TEntity>.Builder
                    >.Create()
                    {
                        return new Builder();
                    }

                    static Builder global::MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure.IEnterpriseBuilder<
                        global::DataFrame<TEntity>,
                        global::DataFrame<TEntity>.Builder
                    >.Create(
                        global::DataFrame<TEntity> source
                    )
                    {
                        return new Builder(source);
                    }
                }
            }

            """;

        await Assert
            .That(NormalizeNewLines(generated.GetText(cancellationToken).ToString()))
            .IsEqualTo(NormalizeNewLines(expected));
    }

    [Test]
    [Arguments(
        """
        using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

        [EnterpriseBuilder]
        public partial class TopLevelBuilder;
        """
    )]
    [Arguments(
        """
        using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

        public class NonPartialStopPlace
        {
            [EnterpriseBuilder]
            public partial class Builder;
        }
        """
    )]
    [Arguments(
        """
        using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

        public partial class StopPlace
        {
            [EnterpriseBuilder]
            public class NonPartialBuilder;
        }
        """
    )]
    public async Task NonMatchingTargets_DoNotEmitBuilderPartials(
        string source,
        CancellationToken cancellationToken
    )
    {
        var (_, runResult) = RunGenerator(source, cancellationToken);

        await Assert.That(runResult.GeneratedTrees).IsEmpty();
    }

    [Test]
    public async Task IncrementalPipeline_CachesOutputOnUnrelatedEdits(
        CancellationToken cancellationToken
    )
    {
        const string initialSource = """
            using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

            namespace Netex;

            public partial class Codespace
            {
                public required string Id { get; init; }
                public required string Xmlns { get; init; }
                public string? XmlnsUrl { get; init; }

                [EnterpriseBuilder]
                public partial class Builder;
            }
            """;

        const string unrelatedSource = "namespace Netex { public class TariffZone { } }";

        var tree1 = CSharpSyntaxTree.ParseText(initialSource, cancellationToken: cancellationToken);
        var tree2 = CSharpSyntaxTree.ParseText(
            unrelatedSource,
            cancellationToken: cancellationToken
        );

        var compilation = CreateCompilation([tree1, tree2]);
        var generator = new EnterpriseBuilderGenerator().AsSourceGenerator();

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [generator],
            driverOptions: new GeneratorDriverOptions(
                IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true
            )
        );

        driver = driver.RunGenerators(compilation, cancellationToken);

        var updatedCompilation = compilation.ReplaceSyntaxTree(
            tree2,
            CSharpSyntaxTree.ParseText(
                "namespace Netex { public class TariffZone { public string? Name => null; } }",
                cancellationToken: cancellationToken
            )
        );

        driver = driver.RunGenerators(updatedCompilation, cancellationToken);
        var secondRun = driver.GetRunResult().Results.Single();

        var outputSteps = secondRun.TrackedOutputSteps.Values.SelectMany(steps => steps).ToArray();
        await Assert.That(outputSteps).IsNotEmpty();

        foreach (var output in outputSteps.SelectMany(s => s.Outputs))
        {
            await Assert.That(output.Reason).IsEqualTo(IncrementalStepRunReason.Cached);
        }
    }

    [Test]
    public async Task CrossAssemblyConsumer_WithoutGenerator_UsesSharedRuntimeExtensionsAndFastPath(
        CancellationToken cancellationToken
    )
    {
        const string modelsSource = """
            using System.Collections.Generic;
            using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

            namespace Netex.Models;

            public partial class Quay
            {
                public string? Id { get; init; }

                [EnterpriseBuilder]
                public partial class Builder
                {
                    internal Builder()
                    {
                        Id = "created-via-delegate";
                    }
                }
            }

            public partial class StopPlace
            {
                public IReadOnlyList<Quay>? Quays { get; init; }
                public IReadOnlyDictionary<string, Quay>? QuaysByCode { get; init; }

                [EnterpriseBuilder]
                public partial class Builder;
            }
            """;

        var (modelsCompilation, modelsRunResult) = RunGenerator(modelsSource, cancellationToken);
        await Assert.That(modelsRunResult.Diagnostics).IsEmpty();
        await Assert
            .That(
                modelsCompilation
                    .GetDiagnostics(cancellationToken)
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
            )
            .IsEmpty();

        using var modelsPeStream = new MemoryStream();
        var modelsEmit = modelsCompilation.Emit(
            modelsPeStream,
            cancellationToken: cancellationToken
        );
        await Assert.That(modelsEmit.Success).IsTrue();
        modelsPeStream.Position = 0;

        // Consumer assembly (e.g. ASP.NET app) does NOT run the source generator and does NOT even need
        // 'using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;' to invoke .Add(...) / .With(...)
        // directly on the concrete builder collections.
        const string consumerSource = """
            using Netex.Models;

            namespace Sample.WebApp;

            public static class StopPlaceEndpoints
            {
                public static (string? ListFirstId, string? ListAddedDefaultId, string? DictKeyId) BuildSample()
                {
                    var builder = new StopPlace.Builder()
                        .WithQuays(q => q
                            .Add(x => x.WithId("STM:Quay:1"))
                            .Add(_ => { })
                            .With(0, x => x.WithId("STM:Quay:1-UPDATED")))
                        .WithQuaysByCode(d => d
                            .With("Q1", x => { }));

                    return (
                        builder.Quays![0].Id,
                        builder.Quays[1].Id,
                        builder.QuaysByCode!["Q1"].Id
                    );
                }
            }
            """;

        var consumerTree = CSharpSyntaxTree.ParseText(
            consumerSource,
            cancellationToken: cancellationToken
        );
        var consumerCompilation = CSharpCompilation.Create(
            assemblyName: "Sample.WebApp",
            syntaxTrees: [consumerTree],
            references:
            [
                .. GetBaseMetadataReferences(),
                MetadataReference.CreateFromImage(modelsPeStream.ToArray()),
            ],
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable
            )
        );

        await Assert
            .That(
                consumerCompilation
                    .GetDiagnostics(cancellationToken)
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
            )
            .IsEmpty();

        using var consumerPeStream = new MemoryStream();
        var consumerEmit = consumerCompilation.Emit(
            consumerPeStream,
            cancellationToken: cancellationToken
        );
        await Assert.That(consumerEmit.Success).IsTrue();

        var loadContext = new System.Runtime.Loader.AssemblyLoadContext(
            "CrossAssemblyTest",
            isCollectible: true
        );
        try
        {
            modelsPeStream.Position = 0;
            consumerPeStream.Position = 0;
            _ = loadContext.LoadFromStream(modelsPeStream);
            var consumerAssembly = loadContext.LoadFromStream(consumerPeStream);
            var buildSample = consumerAssembly
                .GetType("Sample.WebApp.StopPlaceEndpoints")!
                .GetMethod("BuildSample")!;
            var result = ((string?, string?, string?))buildSample.Invoke(null, null)!;

            await Assert.That(result.Item1).IsEqualTo("STM:Quay:1-UPDATED");
            await Assert.That(result.Item2).IsEqualTo("created-via-delegate");
            await Assert.That(result.Item3).IsEqualTo("created-via-delegate");
        }
        finally
        {
            loadContext.Unload();
        }
    }

    [Test]
    public async Task ModelsThatCannotBeConstructedFromAnInitializer_EmitNoBuildAndAreNotNestedAsBuilders(
        CancellationToken cancellationToken
    )
    {
        const string source = """
            using System.Diagnostics.CodeAnalysis;
            using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

            namespace Netex;

            public abstract partial class Zone
            {
                public string? Id { get; init; }

                [EnterpriseBuilder]
                public partial class Builder;
            }

            public partial class TariffZone
            {
                public TariffZone(string id)
                {
                    Id = id;
                }

                public string? Id { get; init; }

                [EnterpriseBuilder]
                public partial class Builder;
            }

            public partial class FareZone
            {
                public string? Id { get; init; }

                // Required, but not init-only, so the builder does not expose it
                public required string Code { get; set; }

                [EnterpriseBuilder]
                public partial class Builder;
            }

            public partial class ScheduledStopPoint
            {
                [SetsRequiredMembers]
                public ScheduledStopPoint()
                {
                    Code = "unknown";
                }

                public string? Id { get; init; }

                public required string Code { get; set; }

                [EnterpriseBuilder]
                public partial class Builder;
            }

            public partial class Network
            {
                public Zone? Zone { get; init; }
                public TariffZone? TariffZone { get; init; }
                public FareZone? FareZone { get; init; }
                public ScheduledStopPoint? StopPoint { get; init; }

                [EnterpriseBuilder]
                public partial class Builder;
            }
            """;

        var (outputCompilation, runResult) = RunGenerator(source, cancellationToken);

        await Assert.That(runResult.Diagnostics).IsEmpty();
        await Assert
            .That(
                outputCompilation
                    .GetDiagnostics(cancellationToken)
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
            )
            .IsEmpty();

        string GeneratedFor(string model)
        {
            return runResult
                .GeneratedTrees.Single(t =>
                    t.FilePath.EndsWith($"Netex.{model}.Builder.g.cs", StringComparison.Ordinal)
                )
                .GetText(cancellationToken)
                .ToString();
        }

        foreach (var model in new[] { "Zone", "TariffZone", "FareZone" })
        {
            var generated = GeneratedFor(model);
            await Assert.That(generated).DoesNotContain(" Build()");
            await Assert.That(generated).DoesNotContain("_snapshot");
            await Assert.That(generated).DoesNotContain("IEnterpriseBuilder");
            await Assert.That(generated).Contains("public string? Id { get; set; }");
        }

        await Assert
            .That(GeneratedFor("ScheduledStopPoint"))
            .Contains("public global::Netex.ScheduledStopPoint Build()");

        // A model without Build is held by its parent as a plain value, like any other property
        var network = GeneratedFor("Network");
        await Assert.That(network).Contains("public global::Netex.Network Build()");
        await Assert.That(network).Contains("public global::Netex.Zone? Zone");
        await Assert.That(network).Contains("public global::Netex.TariffZone? TariffZone");
        await Assert.That(network).Contains("public global::Netex.FareZone? FareZone");
        await Assert
            .That(network)
            .Contains("public global::Netex.ScheduledStopPoint.Builder? StopPoint");
    }

    [Test]
    public async Task BuilderThatDeclaresItsOwnBuild_KeepsItAndIsBuiltThroughItByItsParent(
        CancellationToken cancellationToken
    )
    {
        const string source = """
            using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

            namespace Netex;

            public partial class Operator
            {
                public string? Id { get; init; }

                [EnterpriseBuilder]
                public partial class Builder
                {
                    public Operator Build()
                    {
                        return new Operator { Id = Id ?? "STM:Operator:Default" };
                    }
                }
            }

            public partial class Authority
            {
                public Operator? Operator { get; init; }

                [EnterpriseBuilder]
                public partial class Builder;
            }

            public static class Sample
            {
                public static string? Run()
                {
                    return new Authority.Builder().WithOperator(_ => { }).Build().Operator?.Id;
                }
            }
            """;

        var (outputCompilation, runResult) = RunGenerator(source, cancellationToken);

        await Assert.That(runResult.Diagnostics).IsEmpty();
        await Assert
            .That(
                outputCompilation
                    .GetDiagnostics(cancellationToken)
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
            )
            .IsEmpty();

        var operatorBuilder = runResult
            .GeneratedTrees.Single(t =>
                t.FilePath.EndsWith("Netex.Operator.Builder.g.cs", StringComparison.Ordinal)
            )
            .GetText(cancellationToken)
            .ToString();

        await Assert.That(operatorBuilder).DoesNotContain(" Build()");
        await Assert.That(operatorBuilder).DoesNotContain("_snapshot");
        await Assert.That(operatorBuilder).Contains("IEnterpriseBuilder<");

        var result = InvokeStatic(outputCompilation, "Netex.Sample", "Run", cancellationToken);
        await Assert.That(result).IsEqualTo("STM:Operator:Default");
    }

    [Test]
    public async Task EverySupportedCollectionType_BuildsItsDeclaredTypeAndRoundTripsByReference(
        CancellationToken cancellationToken
    )
    {
        const string source = """
            using System;
            using System.Collections.Concurrent;
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using System.Collections.ObjectModel;
            using System.Linq;
            using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

            namespace Netex;

            public partial class Tag
            {
                public string? Name { get; init; }

                [EnterpriseBuilder]
                public partial class Builder;
            }

            public partial class Catalogue
            {
                public IEnumerable<Tag>? EnumerableTags { get; init; }
                public ICollection<Tag>? CollectionTags { get; init; }
                public IReadOnlyCollection<Tag>? ReadOnlyCollectionTags { get; init; }
                public IList<Tag>? ListInterfaceTags { get; init; }
                public List<Tag>? ListTags { get; init; }
                public HashSet<Tag>? HashSetTags { get; init; }
                public ISet<Tag>? SetTags { get; init; }
                public IReadOnlySet<Tag>? ReadOnlySetTags { get; init; }
                public SortedSet<string>? SortedSetNames { get; init; }
                public Collection<Tag>? ObjectModelTags { get; init; }
                public ReadOnlyCollection<Tag>? ReadOnlyObjectModelTags { get; init; }
                public IImmutableList<Tag>? ImmutableListTags { get; init; }
                public ImmutableHashSet<Tag>? ImmutableHashSetTags { get; init; }
                public IImmutableSet<Tag>? ImmutableSetTags { get; init; }
                public ImmutableSortedSet<string>? ImmutableSortedSetNames { get; init; }
                public Dictionary<string, Tag>? DictionaryTags { get; init; }
                public IDictionary<string, Tag>? DictionaryInterfaceTags { get; init; }
                public SortedDictionary<string, Tag>? SortedDictionaryTags { get; init; }
                public SortedList<string, Tag>? SortedListTags { get; init; }
                public ReadOnlyDictionary<string, Tag>? ReadOnlyDictionaryTags { get; init; }
                public ConcurrentDictionary<string, Tag>? ConcurrentDictionaryTags { get; init; }
                public IImmutableDictionary<string, Tag>? ImmutableDictionaryTags { get; init; }
                public ImmutableSortedDictionary<string, Tag>? ImmutableSortedDictionaryTags { get; init; }

                // Named like the parameters of the lambdas the generated Build method passes
                public IReadOnlyList<Tag> Items { get; init; } = [];
                public IReadOnlyDictionary<string, int> Comparer { get; init; } = new Dictionary<string, int>();
                public Tag? Builder1 { get; init; }

                [EnterpriseBuilder]
                public partial class Builder;
            }

            public static class Sample
            {
                public static string Run()
                {
                    var failures = new List<string>();

                    void Check(string name, object? collection, Type expected, int count)
                    {
                        if (collection is null || !expected.IsInstanceOfType(collection))
                        {
                            failures.Add($"{name}: {collection?.GetType().Name ?? "null"}");
                        }
                        else if (((System.Collections.IEnumerable)collection).Cast<object>().Count() != count)
                        {
                            failures.Add($"{name}: count");
                        }
                    }

                    void CheckAll(Catalogue c, int count)
                    {
                        Check(nameof(c.EnumerableTags), c.EnumerableTags, typeof(IEnumerable<Tag>), count);
                        Check(nameof(c.CollectionTags), c.CollectionTags, typeof(List<Tag>), count);
                        Check(nameof(c.ReadOnlyCollectionTags), c.ReadOnlyCollectionTags, typeof(ImmutableArray<Tag>), count);
                        Check(nameof(c.ListInterfaceTags), c.ListInterfaceTags, typeof(List<Tag>), count);
                        Check(nameof(c.ListTags), c.ListTags, typeof(List<Tag>), count);
                        Check(nameof(c.HashSetTags), c.HashSetTags, typeof(HashSet<Tag>), count);
                        Check(nameof(c.SetTags), c.SetTags, typeof(HashSet<Tag>), count);
                        Check(nameof(c.ReadOnlySetTags), c.ReadOnlySetTags, typeof(ReadOnlySet<Tag>), count);
                        Check(nameof(c.SortedSetNames), c.SortedSetNames, typeof(SortedSet<string>), count);
                        Check(nameof(c.ObjectModelTags), c.ObjectModelTags, typeof(Collection<Tag>), count);
                        Check(nameof(c.ReadOnlyObjectModelTags), c.ReadOnlyObjectModelTags, typeof(ReadOnlyCollection<Tag>), count);
                        Check(nameof(c.ImmutableListTags), c.ImmutableListTags, typeof(ImmutableList<Tag>), count);
                        Check(nameof(c.ImmutableHashSetTags), c.ImmutableHashSetTags, typeof(ImmutableHashSet<Tag>), count);
                        Check(nameof(c.ImmutableSetTags), c.ImmutableSetTags, typeof(ImmutableHashSet<Tag>), count);
                        Check(nameof(c.ImmutableSortedSetNames), c.ImmutableSortedSetNames, typeof(ImmutableSortedSet<string>), count);
                        Check(nameof(c.DictionaryTags), c.DictionaryTags, typeof(Dictionary<string, Tag>), count);
                        Check(nameof(c.DictionaryInterfaceTags), c.DictionaryInterfaceTags, typeof(Dictionary<string, Tag>), count);
                        Check(nameof(c.SortedDictionaryTags), c.SortedDictionaryTags, typeof(SortedDictionary<string, Tag>), count);
                        Check(nameof(c.SortedListTags), c.SortedListTags, typeof(SortedList<string, Tag>), count);
                        Check(nameof(c.ReadOnlyDictionaryTags), c.ReadOnlyDictionaryTags, typeof(ReadOnlyDictionary<string, Tag>), count);
                        Check(nameof(c.ConcurrentDictionaryTags), c.ConcurrentDictionaryTags, typeof(ConcurrentDictionary<string, Tag>), count);
                        Check(nameof(c.ImmutableDictionaryTags), c.ImmutableDictionaryTags, typeof(ImmutableDictionary<string, Tag>), count);
                        Check(nameof(c.ImmutableSortedDictionaryTags), c.ImmutableSortedDictionaryTags, typeof(ImmutableSortedDictionary<string, Tag>), count);
                        Check(nameof(c.Items), c.Items, typeof(IReadOnlyList<Tag>), count);
                        Check(nameof(c.Comparer), c.Comparer, typeof(IReadOnlyDictionary<string, int>), count);
                    }

                    void AddToAll(Catalogue.Builder b, string name)
                    {
                        b.WithEnumerableTags(c => c.Add(t => t.WithName(name)))
                            .WithCollectionTags(c => c.Add(t => t.WithName(name)))
                            .WithReadOnlyCollectionTags(c => c.Add(t => t.WithName(name)))
                            .WithListInterfaceTags(c => c.Add(t => t.WithName(name)))
                            .WithListTags(c => c.Add(t => t.WithName(name)))
                            .WithHashSetTags(c => c.Add(t => t.WithName(name)))
                            .WithSetTags(c => c.Add(t => t.WithName(name)))
                            .WithReadOnlySetTags(c => c.Add(t => t.WithName(name)))
                            .WithSortedSetNames(c => c.Add(name))
                            .WithObjectModelTags(c => c.Add(t => t.WithName(name)))
                            .WithReadOnlyObjectModelTags(c => c.Add(t => t.WithName(name)))
                            .WithImmutableListTags(c => c.Add(t => t.WithName(name)))
                            .WithImmutableHashSetTags(c => c.Add(t => t.WithName(name)))
                            .WithImmutableSetTags(c => c.Add(t => t.WithName(name)))
                            .WithImmutableSortedSetNames(c => c.Add(name))
                            .WithDictionaryTags(c => c.With(name, t => t.WithName(name)))
                            .WithDictionaryInterfaceTags(c => c.With(name, t => t.WithName(name)))
                            .WithSortedDictionaryTags(c => c.With(name, t => t.WithName(name)))
                            .WithSortedListTags(c => c.With(name, t => t.WithName(name)))
                            .WithReadOnlyDictionaryTags(c => c.With(name, t => t.WithName(name)))
                            .WithConcurrentDictionaryTags(c => c.With(name, t => t.WithName(name)))
                            .WithImmutableDictionaryTags(c => c.With(name, t => t.WithName(name)))
                            .WithImmutableSortedDictionaryTags(c => c.With(name, t => t.WithName(name)))
                            .WithItems(c => c.Add(t => t.WithName(name)))
                            .WithComparer(c => c.With(name, 1));
                    }

                    var empty = new Catalogue.Builder().Build();
                    if (empty.Items.Count != 0 || empty.Comparer.Count != 0 || empty.ListTags is not null)
                    {
                        failures.Add("empty");
                    }

                    var builder = new Catalogue.Builder().WithBuilder1(t => t.WithName("nested"));
                    AddToAll(builder, "a");
                    var built = builder.Build();
                    CheckAll(built, 1);

                    // A builder created from the model promotes every collection when it is read
                    var copy = new Catalogue.Builder(built);
                    foreach (var property in typeof(Catalogue.Builder).GetProperties())
                    {
                        if (property.GetValue(copy) is System.Collections.IEnumerable collection)
                        {
                            foreach (var _ in collection) { }
                        }
                    }

                    if (!ReferenceEquals(copy.Build(), built))
                    {
                        failures.Add("round trip");
                    }

                    AddToAll(copy, "b");
                    var rebuilt = copy.Build();
                    CheckAll(rebuilt, 2);
                    CheckAll(built, 1);

                    if (!ReferenceEquals(rebuilt.Builder1, built.Builder1) || rebuilt.Builder1?.Name != "nested")
                    {
                        failures.Add("nested");
                    }

                    if (!ReferenceEquals(rebuilt.ListTags![0], built.ListTags![0]))
                    {
                        failures.Add("element sharing");
                    }

                    return String.Join("; ", failures);
                }
            }
            """;

        var (outputCompilation, runResult) = RunGenerator(source, cancellationToken);

        await Assert.That(runResult.Diagnostics).IsEmpty();

        // Generated code must not even warn
        await Assert
            .That(
                outputCompilation
                    .GetDiagnostics(cancellationToken)
                    .Where(d =>
                        d.Severity == DiagnosticSeverity.Error
                        || (
                            d.Severity == DiagnosticSeverity.Warning
                            && d.Location.SourceTree is { } tree
                            && tree.FilePath.EndsWith(".g.cs", StringComparison.Ordinal)
                        )
                    )
                    .Select(d => d.ToString())
            )
            .IsEmpty();

        var failures = InvokeStatic(outputCompilation, "Netex.Sample", "Run", cancellationToken);
        await Assert.That(failures).IsEqualTo(String.Empty);
    }

    private static object? InvokeStatic(
        Compilation compilation,
        string typeName,
        string methodName,
        CancellationToken cancellationToken
    )
    {
        using var peStream = new MemoryStream();
        var emit = compilation.Emit(peStream, cancellationToken: cancellationToken);
        if (!emit.Success)
        {
            throw new InvalidOperationException(String.Join(Environment.NewLine, emit.Diagnostics));
        }

        peStream.Position = 0;
        var loadContext = new System.Runtime.Loader.AssemblyLoadContext(
            typeName,
            isCollectible: true
        );
        try
        {
            return loadContext
                .LoadFromStream(peStream)
                .GetType(typeName)!
                .GetMethod(methodName)!
                .Invoke(null, null);
        }
        finally
        {
            loadContext.Unload();
        }
    }

    private static object? GetUnionSlotValue(FieldInfo slotField, object builderInstance)
    {
        var slotStruct = slotField.GetValue(builderInstance)!;
        var valueProp = slotField.FieldType.GetProperty("Value")!;
        return valueProp.GetValue(slotStruct);
    }

    private static (Compilation OutputCompilation, GeneratorDriverRunResult RunResult) RunGenerator(
        string source,
        CancellationToken cancellationToken
    )
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
        var compilation = CreateCompilation([syntaxTree]);

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new EnterpriseBuilderGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out var outputCompilation,
            out _,
            cancellationToken
        );

        return (outputCompilation, driver.GetRunResult());
    }

    private static CSharpCompilation CreateCompilation(IEnumerable<SyntaxTree> syntaxTrees)
    {
        return CSharpCompilation.Create(
            assemblyName: "GeneratorTestAssembly",
            syntaxTrees: syntaxTrees,
            references: GetBaseMetadataReferences(),
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable
            )
        );
    }

    private static ImmutableArray<PortableExecutableReference> GetBaseMetadataReferences()
    {
        var paths = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))!
            .Split(Path.PathSeparator)
            .ToHashSet(StringComparer.Ordinal);
        paths.Add(typeof(EnterpriseBuilderAttribute).Assembly.Location);

        return [.. paths.Select(static path => MetadataReference.CreateFromFile(path))];
    }

    private static string NormalizeNewLines(string text)
    {
        return text.Replace("\r\n", "\n");
    }
}
