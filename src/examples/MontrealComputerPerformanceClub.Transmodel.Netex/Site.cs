namespace MontrealComputerPerformanceClub.Transmodel.Netex;

public enum SiteTypeEnumeration
{
    School,
    University,
    Works,
    Office,
    MilitaryBase,
    Retail,
    Transport,
    Sports,
    Government,
    CulturalAttraction,
    Other,
}

public enum CoveredEnumeration
{
    Indoors,
    Outdoors,
    Covered,
    Mixed,
    Unknown,
}

public enum LightingEnumeration
{
    WellLit,
    PoorlyLit,
    Unlit,
    Unknown,
    Other,
}

/// <summary>
/// The <c>RelativeLocationGroup</c> of the schema, which locates a site element relative to its
/// surroundings. Alternative quay descriptors use it too.
/// </summary>
public interface IRelativeLocationGroup
{
    MultilingualString? CrossRoad { get; }

    MultilingualString? Landmark { get; }
}

/// <summary>
/// The <c>SiteElementPropertiesGroup</c> of the schema, which site elements share with path links
/// and navigation paths.
/// </summary>
public interface ISiteElementPropertiesGroup
{
    CoveredEnumeration? Covered { get; }

    LightingEnumeration? Lighting { get; }

    bool? AllAreasWheelchairAccessible { get; }

    int? PersonCapacity { get; }

    PresentationStructure? Presentation { get; }
}

public abstract class SiteElement
    : AddressablePlace,
        IRelativeLocationGroup,
        ISiteElementPropertiesGroup
{
    public AccessibilityAssessment? AccessibilityAssessment { get; init; }

    public MultilingualString? NameSuffix { get; init; }

    public MultilingualString? CrossRoad { get; init; }

    public MultilingualString? Landmark { get; init; }

    public CoveredEnumeration? Covered { get; init; }

    public LightingEnumeration? Lighting { get; init; }

    public bool? AllAreasWheelchairAccessible { get; init; }

    public int? PersonCapacity { get; init; }

    public PresentationStructure? Presentation { get; init; }
}

public abstract class Site : SiteElement
{
    public string? TopographicPlaceRef { get; init; }

    public SiteTypeEnumeration? SiteType { get; init; }

    public bool? AtCentre { get; init; }

    public string? ParentSiteRef { get; init; }
}

public abstract class SiteComponent : SiteElement
{
    public string? SiteRef { get; init; }

    public string? LevelRef { get; init; }
}
