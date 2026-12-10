namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Tests.Netex;

public sealed record MultilingualString(string Value, string? Lang = null);

public partial class PresentationStructure
{
    public string? Colour { get; init; }

    public string? TextColour { get; init; }

    public string? BackgroundColour { get; init; }

    public string? ColourSystem { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class ContactStructure
{
    public MultilingualString? ContactPerson { get; init; }

    public string? Email { get; init; }

    public string? Phone { get; init; }

    public Uri? Url { get; init; }

    public MultilingualString? FurtherDetails { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public enum LimitationStatusEnumeration
{
    False,
    True,
    Unknown,
    Partial,
}

public partial class AccessibilityLimitation : EntityStructure
{
    public LimitationStatusEnumeration WheelchairAccess { get; init; }

    public LimitationStatusEnumeration StepFreeAccess { get; init; }

    public LimitationStatusEnumeration EscalatorFreeAccess { get; init; }

    public LimitationStatusEnumeration LiftFreeAccess { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class AccessibilityAssessment : EntityInVersionStructure
{
    public LimitationStatusEnumeration MobilityImpairedAccess { get; init; }

    public AccessibilityLimitation? Limitation { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public enum AllVehicleModesOfTransportEnumeration
{
    Bus,
    Metro,
    Rail,
    Tram,
    Ferry,
    Coach,
}

public enum LineTypeEnumeration
{
    Local,
    Urban,
    LongDistance,
    Express,
    Flexible,
}

public enum SiteTypeEnumeration
{
    Rail,
    Metro,
    Bus,
    Airport,
    Harbour,
}

public enum StopTypeEnumeration
{
    OnstreetBus,
    OnstreetTram,
    RailStation,
    MetroStation,
    BusStation,
    CoachStation,
    Airport,
    FerryPort,
}

public enum InterchangeWeightingEnumeration
{
    NoInterchange,
    InterchangeAllowed,
    RecommendedInterchange,
    PreferredInterchange,
}

public enum DirectionTypeEnumeration
{
    Inbound,
    Outbound,
    Clockwise,
    Anticlockwise,
}

public abstract class EntityStructure
{
    public required string Id { get; init; }

    public virtual string NameOfClass
    {
        get { return GetType().Name; }
    }
}

public abstract class EntityInVersionStructure : EntityStructure
{
    public string? Version { get; init; }

    public DateTimeOffset? Created { get; init; }

    public DateTimeOffset? Changed { get; init; }
}

public abstract class DataManagedObjectStructure : EntityInVersionStructure
{
    public string? DataSourceRef { get; init; }

    public string? ResponsibilitySetRef { get; init; }
}

public partial class Line : DataManagedObjectStructure
{
    public required MultilingualString Name { get; init; }

    public MultilingualString? ShortName { get; init; }

    public MultilingualString? Description { get; init; }

    public AllVehicleModesOfTransportEnumeration TransportMode { get; init; }

    public Uri? Url { get; init; }

    public string? PublicCode { get; init; }

    public string? PrivateCode { get; init; }

    public string? AuthorityRef { get; init; }

    public string? OperatorRef { get; init; }

    public LineTypeEnumeration? LineType { get; init; }

    public bool Monitored { get; init; }

    public bool RestrictedLine { get; init; }

    public PresentationStructure? Presentation { get; init; }

    public ContactStructure? ContactDetails { get; init; }

    public AccessibilityAssessment? AccessibilityAssessment { get; init; }

    public bool HasPresentation
    {
        get { return Presentation is not null; }
    }

    [EnterpriseBuilder]
    public partial class Builder;
}

public abstract class SiteElement : DataManagedObjectStructure
{
    public required MultilingualString Name { get; init; }

    public MultilingualString? ShortName { get; init; }

    public MultilingualString? CrossRoad { get; init; }

    public MultilingualString? Landmark { get; init; }

    public PresentationStructure? Presentation { get; init; }

    public AccessibilityAssessment? AccessibilityAssessment { get; init; }
}

public abstract class Site : SiteElement
{
    public string? TopographicPlaceRef { get; init; }

    public SiteTypeEnumeration? SiteType { get; init; }

    public bool AtCentre { get; init; }
}

public partial class Quay : SiteElement
{
    public string? PublicCode { get; init; }

    public float? CompassBearing { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class StopPlace : Site
{
    public string? PublicCode { get; init; }

    public StopTypeEnumeration StopPlaceType { get; init; }

    public bool BorderCrossing { get; init; }

    public InterchangeWeightingEnumeration? Weighting { get; init; }

    public required IReadOnlyList<Quay> Quays { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class ServiceJourney : DataManagedObjectStructure
{
    public TimeOnly DepartureTime { get; init; }

    public TimeSpan? JourneyDuration { get; init; }

    public int DayOffset { get; init; }

    public required string LineRef { get; init; }

    public string? OperatorRef { get; init; }

    public DirectionTypeEnumeration DirectionType { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}
