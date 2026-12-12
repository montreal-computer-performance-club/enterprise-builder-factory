using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

namespace MontrealComputerPerformanceClub.Transmodel.Netex;

public enum DirectionTypeEnumeration
{
    Inbound,
    Outbound,
    Clockwise,
    Anticlockwise,
}

public enum TimingPointStatusEnumeration
{
    TimingPoint,
    SecondaryTimingPoint,
    NotTimingPoint,
}

public enum ServiceJourneyPatternTypeEnumeration
{
    Passenger,
    GarageRunOut,
    GarageRunIn,
    TurningManoeuvre,
    Other,
}

public enum StopUseEnumeration
{
    Access,
    InterchangeOnly,
    Passthrough,
    NoBoardingOrAlighting,
}

public abstract class TimingPoint : Point
{
    public TimingPointStatusEnumeration? TimingPointStatus { get; init; }

    public TimeSpan? AllowedForWaitTime { get; init; }
}

public partial class ScheduledStopPoint : TimingPoint
{
    public IReadOnlyList<string> TariffZones { get; init; } = [];

    public MultilingualString? ShortName { get; init; }

    public MultilingualString? Description { get; init; }

    public string? PublicCode { get; init; }

    public string? PrivateCode { get; init; }

    public StopTypeEnumeration? StopType { get; init; }

    public float? CompassBearing { get; init; }

    public PresentationStructure? Presentation { get; init; }

    public bool? ForAlighting { get; init; }

    public bool? ForBoarding { get; init; }

    public bool? RequestStop { get; init; }

    public string? TopographicPlaceRef { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class PointOnRoute : PointInLinkSequence
{
    public required string PointRef { get; init; }

    public string? OnwardRouteLinkRef { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class Route : LinkSequence
{
    public string? LineRef { get; init; }

    public DirectionTypeEnumeration? DirectionType { get; init; }

    public IReadOnlyList<PointOnRoute> PointsInSequence { get; init; } = [];

    public string? InverseRouteRef { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class StopPointInJourneyPattern : PointInLinkSequence
{
    public required string ScheduledStopPointRef { get; init; }

    public string? OnwardTimingLinkRef { get; init; }

    public bool? IsWaitPoint { get; init; }

    public TimeSpan? WaitTime { get; init; }

    public bool? ForAlighting { get; init; }

    public bool? ForBoarding { get; init; }

    public string? DestinationDisplayRef { get; init; }

    public bool? RequestStop { get; init; }

    public StopUseEnumeration? StopUse { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

/// <summary>
/// The schema lets a plain journey pattern be used as well; only its service specialisation is
/// buildable here.
/// </summary>
public abstract class JourneyPattern : LinkSequence
{
    public string? RouteRef { get; init; }

    public DirectionTypeEnumeration? DirectionType { get; init; }

    public string? DestinationDisplayRef { get; init; }

    public IReadOnlyList<StopPointInJourneyPattern> PointsInSequence { get; init; } = [];
}

public partial class ServiceJourneyPattern : JourneyPattern
{
    public ServiceJourneyPatternTypeEnumeration? ServiceJourneyPatternType { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public abstract class StopAssignment : Assignment
{
    public bool? BoardingUse { get; init; }

    public bool? AlightingUse { get; init; }

    public string? PrivateCode { get; init; }

    public string? ScheduledStopPointRef { get; init; }
}

public partial class PassengerStopAssignment : StopAssignment
{
    public string? StopPlaceRef { get; init; }

    public string? QuayRef { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}
