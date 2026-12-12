using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

namespace MontrealComputerPerformanceClub.Transmodel.Netex;

public enum LimitationStatusEnumeration
{
    False,
    True,
    Unknown,
    Partial,
}

public partial class AccessibilityLimitation : VersionedChildStructure
{
    public LimitationStatusEnumeration WheelchairAccess { get; init; }

    public LimitationStatusEnumeration? StepFreeAccess { get; init; }

    public LimitationStatusEnumeration? EscalatorFreeAccess { get; init; }

    public LimitationStatusEnumeration? LiftFreeAccess { get; init; }

    public LimitationStatusEnumeration? AudibleSignalsAvailable { get; init; }

    public LimitationStatusEnumeration? VisualSignsAvailable { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class AccessibilityAssessment : VersionedChildStructure
{
    public LimitationStatusEnumeration MobilityImpairedAccess { get; init; }

    /// <summary>
    /// The one limitation that the <c>limitations</c> element of the schema holds.
    /// </summary>
    public AccessibilityLimitation? Limitation { get; init; }

    public MultilingualString? Comment { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}
