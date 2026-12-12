using MontrealComputerPerformanceClub.Transmodel.Netex;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Tests;

public class NetexExampleTests
{
    [Test]
    public async Task PublicationDelivery_BuiltFromScratchWithEveryFrame_HoldsTheGraphAndRoundTripsByReference()
    {
        var delivery = CreateDelivery(journeyCount: 3, stopCount: 4);

        var composite = (CompositeFrame)delivery.DataObjects.Single();
        await Assert.That(composite.Frames.Count).IsEqualTo(4);

        var resources = composite.Frames.OfType<ResourceFrame>().Single();
        await Assert
            .That(resources.Organisations.Select(organisation => organisation.NameOfClass))
            .IsEquivalentTo(["Authority", "Operator"]);

        var sites = composite.Frames.OfType<SiteFrame>().Single();
        var station = sites.StopPlaces.Single();
        await Assert.That(station.Quays.Count).IsEqualTo(4);
        await Assert.That(station.Centroid!.Location!.Latitude).IsEqualTo(45.5152);
        await Assert.That(station.Quays[1].TransportMode).IsEqualTo(Mode);
        await Assert.That(station.ValidBetween.Single().FromDate).IsEqualTo(ValidFrom);

        var services = composite.Frames.OfType<ServiceFrame>().Single();
        await Assert
            .That(services.Network!.GroupsOfLines.Single().Members)
            .IsEquivalentTo(["STM:Line:2"]);
        await Assert
            .That(services.Lines.Single().PaymentMethods)
            .IsEquivalentTo([PaymentMethodEnumeration.ContactlessTravelCard]);
        await Assert.That(services.Routes.Single().PointsInSequence.Count).IsEqualTo(4);
        await Assert.That(services.JourneyPatterns.Single().PointsInSequence[3].Order).IsEqualTo(4);
        await Assert.That(services.ScheduledStopPoints.Count).IsEqualTo(4);
        await Assert.That(services.StopAssignments[2].QuayRef).IsEqualTo("STM:Quay:3");

        var timetable = composite.Frames.OfType<TimetableFrame>().Single();
        await Assert.That(timetable.VehicleJourneys.Count).IsEqualTo(3);
        await Assert
            .That(timetable.VehicleJourneys[2].PassingTimes[1].DepartureTime)
            .IsEqualTo(new TimeOnly(5, 24));

        // Every buildable level gives back what it was created from, read or not
        await Assert
            .That(new PublicationDelivery.Builder(delivery).Build())
            .IsSameReferenceAs(delivery);
        await Assert
            .That(new CompositeFrame.Builder(composite).Build())
            .IsSameReferenceAs(composite);

        var siteBuilder = new SiteFrame.Builder(sites);
        await Assert.That(siteBuilder.StopPlaces![0].Quays![3].PublicCode).IsEqualTo("4");
        await Assert.That(siteBuilder.StopPlaces[0].ValidBetween![0].FromDate).IsEqualTo(ValidFrom);
        await Assert.That(siteBuilder.Build()).IsSameReferenceAs(sites);

        var serviceBuilder = new ServiceFrame.Builder(services);
        await Assert
            .That(serviceBuilder.Network!.GroupsOfLines![0].MainLineRef)
            .IsEqualTo("STM:Line:2");
        await Assert.That(serviceBuilder.Lines![0].Presentation!.Colour).IsEqualTo("EF8122");
        await Assert
            .That(serviceBuilder.JourneyPatterns![0].PointsInSequence![2].ScheduledStopPointRef)
            .IsEqualTo("STM:ScheduledStopPoint:3");
        await Assert.That(serviceBuilder.Build()).IsSameReferenceAs(services);
    }

    [Test]
    public async Task TimetableFrame_AccumulatedOverSnapshots_SharesEveryJourneyAndPassingTimeThatDidNotChange()
    {
        var delivery = CreateDelivery(journeyCount: 40, stopCount: 12);
        var timetable = ((CompositeFrame)delivery.DataObjects.Single())
            .Frames.OfType<TimetableFrame>()
            .Single();

        // One long-lived builder for the frame, a snapshot after each round of updates
        var accumulator = new TimetableFrame.Builder(timetable);
        await Assert.That(accumulator.Build()).IsSameReferenceAs(timetable);

        // A round that only looks at a journey
        await Assert
            .That(accumulator.VehicleJourneys![7].PassingTimes![5].DepartureDayOffset)
            .IsEqualTo(0);
        await Assert.That(accumulator.Build()).IsSameReferenceAs(timetable);

        // A round that retimes one stop of one journey
        accumulator.VehicleJourneys[7].PassingTimes![5].DepartureTime = new TimeOnly(23, 59);
        var first = accumulator.Build();

        await Assert.That(first).IsNotSameReferenceAs(timetable);
        await Assert.That(first.Name).IsEqualTo(timetable.Name);
        await Assert.That(first.ValidBetween).IsSameReferenceAs(timetable.ValidBetween);
        await Assert.That(first.VehicleJourneys.Count).IsEqualTo(40);

        for (var i = 0; i < first.VehicleJourneys.Count; i++)
        {
            if (i != 7)
            {
                await Assert
                    .That(first.VehicleJourneys[i])
                    .IsSameReferenceAs(timetable.VehicleJourneys[i]);
            }
        }

        var before = timetable.VehicleJourneys[7];
        var after = first.VehicleJourneys[7];
        await Assert.That(after).IsNotSameReferenceAs(before);
        await Assert.That(after.DayTypes).IsSameReferenceAs(before.DayTypes);
        await Assert.That(after.PassingTimes[5].DepartureTime).IsEqualTo(new TimeOnly(23, 59));
        await Assert.That(before.PassingTimes[5].DepartureTime).IsEqualTo(new TimeOnly(6, 22));

        for (var i = 0; i < after.PassingTimes.Count; i++)
        {
            if (i != 5)
            {
                await Assert.That(after.PassingTimes[i]).IsSameReferenceAs(before.PassingTimes[i]);
            }
        }

        // A round that changes the frame itself, and one that repeats a value it already has
        accumulator.WithMonitored(true);
        var second = accumulator.Build();

        await Assert.That(second.Monitored).IsTrue();
        await Assert.That(second.VehicleJourneys).IsSameReferenceAs(first.VehicleJourneys);

        accumulator.WithMonitored(true).WithHeadwayService(null);
        accumulator.VehicleJourneys[7].PassingTimes![5].DepartureDayOffset = 0;
        await Assert.That(accumulator.Build()).IsSameReferenceAs(second);

        // A round that adds a journey and cancels another
        accumulator.VehicleJourneys.RemoveAt(0);
        accumulator.VehicleJourneys.Add(journey =>
            journey.WithId("STM:ServiceJourney:Extra").WithLineRef("STM:Line:2")
        );
        var third = accumulator.Build();

        await Assert.That(third.VehicleJourneys.Count).IsEqualTo(40);
        await Assert.That(third.VehicleJourneys[0]).IsSameReferenceAs(second.VehicleJourneys[1]);
        await Assert.That(third.VehicleJourneys[6]).IsSameReferenceAs(after);
        await Assert.That(third.VehicleJourneys[39].Id).IsEqualTo("STM:ServiceJourney:Extra");
        await Assert.That(second.VehicleJourneys.Count).IsEqualTo(40);
        await Assert.That(second.VehicleJourneys[0].Id).IsEqualTo("STM:ServiceJourney:0");
    }

    private const AllPublicTransportModesEnumeration Mode =
        AllPublicTransportModesEnumeration.Metro;

    private static readonly DateTimeOffset ValidFrom = new(
        2026,
        12,
        13,
        0,
        0,
        0,
        TimeSpan.FromHours(-5)
    );

    private static MultilingualString French(string value)
    {
        return new MultilingualString(value, "fr-CA");
    }

    // A network of one metro line that calls at every quay of one station, which is not much of a
    // network but has every kind of object in it.
    private static PublicationDelivery CreateDelivery(int journeyCount, int stopCount)
    {
        var resources = new ResourceFrame.Builder()
            .WithId("STM:ResourceFrame:1")
            .WithOrganisations(organisations =>
                organisations
                    .Add(
                        new Authority.Builder()
                            .WithId("ARTM:Authority:1")
                            .WithName(French("Autorité régionale de transport métropolitain"))
                            .WithShortName(French("ARTM"))
                            .Build()
                    )
                    .Add(
                        new Operator.Builder()
                            .WithId("STM:Operator:1")
                            .WithName(French("Société de transport de Montréal"))
                            .WithPrimaryMode(Mode)
                            .WithContactDetails(contact =>
                                contact
                                    .WithUrl(new Uri("https://www.stm.info"))
                                    .WithPhone("514-786-4636")
                            )
                            .Build()
                    )
            )
            .Build();

        var sites = new SiteFrame.Builder()
            .WithId("STM:SiteFrame:1")
            .WithStopPlaces(stopPlaces =>
                stopPlaces.Add(station =>
                {
                    station
                        .WithId("STM:StopPlace:Berri-UQAM")
                        .WithName(French("Station Berri-UQAM"))
                        .WithValidBetween(validity => validity.Add(v => v.WithFromDate(ValidFrom)))
                        .WithKeyList(keys =>
                            keys.Add(k => k.WithKey("gtfs").WithValue("STATION_M118"))
                        )
                        .WithCentroid(centroid =>
                            centroid.WithLocation(l =>
                                l.WithLongitude(-73.5612).WithLatitude(45.5152)
                            )
                        )
                        .WithTransportMode(Mode)
                        .WithStopPlaceType(StopTypeEnumeration.MetroStation)
                        .WithAccessibilityAssessment(assessment =>
                            assessment
                                .WithMobilityImpairedAccess(LimitationStatusEnumeration.Partial)
                                .WithLimitation(limitation =>
                                    limitation.WithWheelchairAccess(
                                        LimitationStatusEnumeration.True
                                    )
                                )
                        );

                    for (var stop = 1; stop <= stopCount; stop++)
                    {
                        var code = stop.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        station.WithQuays(quays =>
                            quays.Add(quay =>
                                quay.WithId($"STM:Quay:{code}")
                                    .WithPublicCode(code)
                                    .WithTransportMode(Mode)
                                    .WithQuayType(QuayTypeEnumeration.MetroPlatform)
                                    .WithCompassBearing(stop * 10.0f)
                            )
                        );
                    }
                })
            )
            .Build();

        var services = new ServiceFrame.Builder()
            .WithId("STM:ServiceFrame:1")
            .WithNetwork(network =>
                network
                    .WithId("STM:Network:Metro")
                    .WithName(French("Métro de Montréal"))
                    .WithTransportOrganisationRef("STM:Operator:1")
                    .WithGroupsOfLines(groups =>
                        groups.Add(group =>
                            group
                                .WithId("STM:GroupOfLines:Orange")
                                .WithMainLineRef("STM:Line:2")
                                .WithMembers(members => members.Add("STM:Line:2"))
                                .WithGroupOfLinesType(GroupOfLinesTypeEnumeration.Marketing)
                        )
                    )
            )
            .WithLines(lines =>
                lines.Add(line =>
                    line.WithId("STM:Line:2")
                        .WithName(French("Ligne 2 - Orange"))
                        .WithTransportMode(Mode)
                        .WithOperatorRef("STM:Operator:1")
                        .WithLineType(LineTypeEnumeration.Urban)
                        .WithPresentation(p => p.WithColour("EF8122").WithTextColour("FFFFFF"))
                        .WithPaymentMethods(p =>
                            p.Add(PaymentMethodEnumeration.ContactlessTravelCard)
                        )
                        .WithPurchaseMoment(p =>
                            p.Add(PurchaseMomentEnumeration.BeforeBoardingOnly)
                        )
                )
            )
            .WithDestinationDisplays(displays =>
                displays.Add(display =>
                    display
                        .WithId("STM:DestinationDisplay:Montmorency")
                        .WithFrontText(French("Montmorency"))
                )
            )
            .WithRoutes(routes =>
                routes.Add(route => route.WithId("STM:Route:2-N").WithLineRef("STM:Line:2"))
            )
            .WithJourneyPatterns(patterns =>
                patterns.Add(pattern =>
                    pattern
                        .WithId("STM:ServiceJourneyPattern:2-N")
                        .WithRouteRef("STM:Route:2-N")
                        .WithDirectionType(DirectionTypeEnumeration.Outbound)
                        .WithDestinationDisplayRef("STM:DestinationDisplay:Montmorency")
                )
            );

        for (var stop = 1; stop <= stopCount; stop++)
        {
            var order = stop;
            var pointRef = $"STM:ScheduledStopPoint:{order}";

            services
                .WithScheduledStopPoints(points =>
                    points.Add(point =>
                        point
                            .WithId(pointRef)
                            .WithName(French($"Arrêt {order}"))
                            .WithLocation(l => l.WithLongitude(-73.56 + order).WithLatitude(45.51))
                            .WithForBoarding(true)
                    )
                )
                .WithStopAssignments(assignments =>
                    assignments.Add(assignment =>
                        assignment
                            .WithId($"STM:PassengerStopAssignment:{order}")
                            .WithOrder(order)
                            .WithScheduledStopPointRef(pointRef)
                            .WithStopPlaceRef("STM:StopPlace:Berri-UQAM")
                            .WithQuayRef($"STM:Quay:{order}")
                    )
                );

            services
                .Routes![0]
                .WithPointsInSequence(points =>
                    points.Add(point => point.WithOrder(order).WithPointRef(pointRef))
                );
            services
                .JourneyPatterns![0]
                .WithPointsInSequence(points =>
                    points.Add(point =>
                        point
                            .WithId($"STM:StopPointInJourneyPattern:{order}")
                            .WithOrder(order)
                            .WithScheduledStopPointRef(pointRef)
                    )
                );
        }

        var timetable = new TimetableFrame.Builder()
            .WithId("STM:TimetableFrame:1")
            .WithName(French("Horaire d'hiver"))
            .WithValidBetween(validity => validity.Add(v => v.WithFromDate(ValidFrom)))
            .WithVehicleModes(modes => modes.Add(Mode));

        for (var journey = 0; journey < journeyCount; journey++)
        {
            var departure = new TimeOnly(5, 0).AddMinutes(journey * 10);

            timetable.WithVehicleJourneys(journeys =>
                journeys.Add(builder =>
                {
                    builder
                        .WithId($"STM:ServiceJourney:{journey}")
                        .WithLineRef("STM:Line:2")
                        .WithJourneyPatternRef("STM:ServiceJourneyPattern:2-N")
                        .WithOperatorRef("STM:Operator:1")
                        .WithDepartureTime(departure)
                        .WithJourneyDuration(TimeSpan.FromMinutes(stopCount * 2))
                        .WithDayTypes(dayTypes => dayTypes.Add("STM:DayType:Weekday"));

                    for (var stop = 1; stop <= stopCount; stop++)
                    {
                        var order = stop;
                        builder.WithPassingTimes(times =>
                            times.Add(time =>
                                time.WithPointInJourneyPatternRef(
                                        $"STM:StopPointInJourneyPattern:{order}"
                                    )
                                    .WithArrivalTime(departure.AddMinutes((order * 2) - 1))
                                    .WithDepartureTime(departure.AddMinutes(order * 2))
                            )
                        );
                    }
                })
            );
        }

        return new PublicationDelivery.Builder()
            .WithVersion("1.2")
            .WithPublicationTimestamp(ValidFrom)
            .WithParticipantRef("STM")
            .WithDataObjects(frames =>
                frames.Add(
                    new CompositeFrame.Builder()
                        .WithId("STM:CompositeFrame:1")
                        .WithFrames(f =>
                            f.Add(resources).Add(sites).Add(services.Build()).Add(timetable.Build())
                        )
                        .Build()
                )
            )
            .Build();
    }
}
