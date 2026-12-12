using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

namespace MontrealComputerPerformanceClub.Transmodel.Netex;

public abstract class VersionFrame : DataManagedObjectStructure
{
    public MultilingualString? Name { get; init; }

    public MultilingualString? Description { get; init; }

    public string? TypeOfFrameRef { get; init; }

    public IReadOnlyList<string> Prerequisites { get; init; } = [];
}

/// <summary>
/// The frames that hold data. The schema keeps them apart from the frames that hold other frames
/// only by convention.
/// </summary>
public abstract class CommonVersionFrame : VersionFrame;

public partial class ResourceFrame : CommonVersionFrame
{
    public IReadOnlyList<Organisation> Organisations { get; init; } = [];

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class SiteFrame : CommonVersionFrame
{
    public IReadOnlyList<StopPlace> StopPlaces { get; init; } = [];

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class ServiceFrame : CommonVersionFrame
{
    public Network? Network { get; init; }

    public IReadOnlyList<Route> Routes { get; init; } = [];

    public IReadOnlyList<Line> Lines { get; init; } = [];

    public IReadOnlyList<DestinationDisplay> DestinationDisplays { get; init; } = [];

    public IReadOnlyList<ScheduledStopPoint> ScheduledStopPoints { get; init; } = [];

    public IReadOnlyList<PassengerStopAssignment> StopAssignments { get; init; } = [];

    public IReadOnlyList<ServiceJourneyPattern> JourneyPatterns { get; init; } = [];

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class TimetableFrame : CommonVersionFrame
{
    public IReadOnlyList<AllPublicTransportModesEnumeration> VehicleModes { get; init; } = [];

    public bool? HeadwayService { get; init; }

    public bool? Monitored { get; init; }

    public IReadOnlyList<ServiceJourney> VehicleJourneys { get; init; } = [];

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class CompositeFrame : CommonVersionFrame
{
    public IReadOnlyList<CommonVersionFrame> Frames { get; init; } = [];

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class PublicationDelivery
{
    public required string Version { get; init; }

    public required DateTimeOffset PublicationTimestamp { get; init; }

    public required string ParticipantRef { get; init; }

    public MultilingualString? Description { get; init; }

    public IReadOnlyList<CommonVersionFrame> DataObjects { get; init; } = [];

    [EnterpriseBuilder]
    public partial class Builder;
}
