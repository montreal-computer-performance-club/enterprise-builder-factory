using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

namespace MontrealComputerPerformanceClub.Transmodel.Netex;

public enum StopTypeEnumeration
{
    OnstreetBus,
    OnstreetTram,
    Airport,
    RailStation,
    MetroStation,
    BusStation,
    CoachStation,
    TramStation,
    HarbourPort,
    FerryPort,
    FerryStop,
    LiftStation,
    VehicleRailInterchange,
    TaxiRank,
    Other,
}

public enum QuayTypeEnumeration
{
    AirlineGate,
    RailPlatform,
    MetroPlatform,
    CoachStop,
    BusStop,
    BusPlatform,
    BusBay,
    TramPlatform,
    TramStop,
    BoatQuay,
    FerryLanding,
    Other,
}

public enum InterchangeWeightingEnumeration
{
    NoInterchange,
    InterchangeAllowed,
    RecommendedInterchange,
    PreferredInterchange,
}

/// <summary>
/// The <c>StopIdentifierGroup</c> of the schema, which stop places share with flexible stop
/// places.
/// </summary>
public interface IStopIdentifierGroup
{
    string? PublicCode { get; }
}

/// <summary>
/// The <c>StopPlaceComponentPropertyGroup</c> of the schema. A stop place has these properties
/// in common with the components inside it, such as its quays, without being one of them: the
/// schema gives the group to both branches, where C# can only repeat the properties.
/// </summary>
public interface IStopPlaceComponentPropertyGroup
{
    AllPublicTransportModesEnumeration? TransportMode { get; }

    IReadOnlyList<AllPublicTransportModesEnumeration> OtherTransportModes { get; }

    IReadOnlyList<string> TariffZones { get; }
}

public abstract class StopPlaceComponent : SiteComponent, IStopPlaceComponentPropertyGroup
{
    public AllPublicTransportModesEnumeration? TransportMode { get; init; }

    public IReadOnlyList<AllPublicTransportModesEnumeration> OtherTransportModes { get; init; } =
    [];

    public IReadOnlyList<string> TariffZones { get; init; } = [];
}

public abstract class StopPlaceSpace : StopPlaceComponent
{
    /// <summary>
    /// The schema defaults this to true, so null stands for true.
    /// </summary>
    public bool? BoardingUse { get; init; }

    /// <summary>
    /// The schema defaults this to true, so null stands for true.
    /// </summary>
    public bool? AlightingUse { get; init; }

    public MultilingualString? Label { get; init; }
}

public partial class Quay : StopPlaceSpace
{
    public string? PublicCode { get; init; }

    public string? PlateCode { get; init; }

    public string? ShortCode { get; init; }

    public float? CompassBearing { get; init; }

    public QuayTypeEnumeration? QuayType { get; init; }

    public string? ParentQuayRef { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class StopPlace : Site, IStopIdentifierGroup, IStopPlaceComponentPropertyGroup
{
    public string? PublicCode { get; init; }

    public AllPublicTransportModesEnumeration? TransportMode { get; init; }

    public IReadOnlyList<AllPublicTransportModesEnumeration> OtherTransportModes { get; init; } =
    [];

    public IReadOnlyList<string> TariffZones { get; init; } = [];

    public StopTypeEnumeration? StopPlaceType { get; init; }

    public bool BorderCrossing { get; init; }

    public InterchangeWeightingEnumeration? Weighting { get; init; }

    public IReadOnlyList<Quay> Quays { get; init; } = [];

    [EnterpriseBuilder]
    public partial class Builder;
}
