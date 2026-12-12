using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

namespace MontrealComputerPerformanceClub.Transmodel.Netex;

public abstract class Journey : LinkSequence
{
    public AllPublicTransportModesEnumeration? TransportMode { get; init; }

    public bool? Monitored { get; init; }

    public AccessibilityAssessment? AccessibilityAssessment { get; init; }
}

/// <summary>
/// The <c>ServiceTimeGroup</c> of the schema, which service journeys share with vehicle journeys
/// and special services.
/// </summary>
public interface IServiceTimeGroup
{
    TimeOnly? DepartureTime { get; }

    int? DepartureDayOffset { get; }

    TimeSpan? JourneyDuration { get; }
}

public partial class ServiceJourney : Journey, IServiceTimeGroup
{
    public TimeOnly? DepartureTime { get; init; }

    public int? DepartureDayOffset { get; init; }

    public TimeSpan? JourneyDuration { get; init; }

    public IReadOnlyList<string> DayTypes { get; init; } = [];

    public string? RouteRef { get; init; }

    public string? JourneyPatternRef { get; init; }

    public string? VehicleTypeRef { get; init; }

    public string? BlockRef { get; init; }

    public string? PublicCode { get; init; }

    public string? OperatorRef { get; init; }

    public string? LineRef { get; init; }

    public DirectionTypeEnumeration? DirectionType { get; init; }

    public IReadOnlyList<TimetabledPassingTime> PassingTimes { get; init; } = [];

    [EnterpriseBuilder]
    public partial class Builder;
}

public abstract class PassingTime : VersionedChildStructure
{
    public string? JourneyRef { get; init; }

    public bool? AlightAndReboard { get; init; }

    public required string PointInJourneyPatternRef { get; init; }
}

public partial class TimetabledPassingTime : PassingTime
{
    public TimeOnly? ArrivalTime { get; init; }

    public int ArrivalDayOffset { get; init; }

    public TimeOnly? DepartureTime { get; init; }

    public int DepartureDayOffset { get; init; }

    public TimeSpan? WaitingTime { get; init; }

    public TimeOnly? LatestArrivalTime { get; init; }

    public TimeOnly? EarliestDepartureTime { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}
