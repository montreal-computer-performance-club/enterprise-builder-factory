using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

namespace MontrealComputerPerformanceClub.Transmodel.Netex;

public enum LineTypeEnumeration
{
    Local,
    Urban,
    LongDistance,
    Express,
    Seasonal,
    Replacement,
    Flexible,
    Other,
}

public enum GroupOfLinesTypeEnumeration
{
    Marketing,
    Administrative,
    Scheduling,
    Control,
    Tariff,
    Other,
}

public enum PaymentMethodEnumeration
{
    Cash,
    CashExactChangeOnly,
    CreditCard,
    DebitCard,
    TravelCard,
    ContactlessPaymentCard,
    ContactlessTravelCard,
    MobileApp,
    Other,
}

public enum PurchaseMomentEnumeration
{
    InAdvance,
    InAdvanceOnly,
    BeforeBoarding,
    BeforeBoardingOnly,
    OnBoarding,
    OnBoardingOnly,
    AfterBoarding,
    NoTicketRequired,
    Other,
}

/// <summary>
/// The <c>LinePaymentMethodGroup</c> of the schema, which a line and a group of lines both
/// have, although neither derives from the other.
/// </summary>
public interface ILinePaymentMethodGroup
{
    IReadOnlyList<PaymentMethodEnumeration> PaymentMethods { get; }

    IReadOnlyList<PurchaseMomentEnumeration> PurchaseMoment { get; }
}

public partial class Line : DataManagedObjectStructure, ILinePaymentMethodGroup
{
    public required MultilingualString Name { get; init; }

    public MultilingualString? ShortName { get; init; }

    public MultilingualString? Description { get; init; }

    public AllPublicTransportModesEnumeration? TransportMode { get; init; }

    public Uri? Url { get; init; }

    public string? PublicCode { get; init; }

    public string? PrivateCode { get; init; }

    public string? AuthorityRef { get; init; }

    public string? OperatorRef { get; init; }

    public LineTypeEnumeration? LineType { get; init; }

    public bool RestrictedLine { get; init; }

    public bool? Monitored { get; init; }

    public IReadOnlyList<string> Routes { get; init; } = [];

    public PresentationStructure? Presentation { get; init; }

    public PresentationStructure? AlternativePresentation { get; init; }

    public IReadOnlyList<PaymentMethodEnumeration> PaymentMethods { get; init; } = [];

    public IReadOnlyList<PurchaseMomentEnumeration> PurchaseMoment { get; init; } = [];

    public ContactStructure? ContactDetails { get; init; }

    public AccessibilityAssessment? AccessibilityAssessment { get; init; }

    /// <summary>
    /// Not part of the schema: a computed property, which a builder has no counterpart for.
    /// </summary>
    public bool HasPresentation
    {
        get { return Presentation is not null; }
    }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class GroupOfLines : GroupOfEntities, ILinePaymentMethodGroup
{
    public IReadOnlyList<string> Members { get; init; } = [];

    public string? MainLineRef { get; init; }

    public AllPublicTransportModesEnumeration? TransportMode { get; init; }

    public GroupOfLinesTypeEnumeration? GroupOfLinesType { get; init; }

    public IReadOnlyList<PaymentMethodEnumeration> PaymentMethods { get; init; } = [];

    public IReadOnlyList<PurchaseMomentEnumeration> PurchaseMoment { get; init; } = [];

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class Network : GroupOfLines
{
    public string? TransportOrganisationRef { get; init; }

    public IReadOnlyList<GroupOfLines> GroupsOfLines { get; init; } = [];

    [EnterpriseBuilder]
    public new partial class Builder;
}

public partial class DestinationDisplay : DataManagedObjectStructure
{
    public MultilingualString? Name { get; init; }

    public MultilingualString? ShortName { get; init; }

    public MultilingualString? SideText { get; init; }

    public MultilingualString? FrontText { get; init; }

    public MultilingualString? DriverDisplayText { get; init; }

    public string? ShortCode { get; init; }

    public string? PublicCode { get; init; }

    public string? PrivateCode { get; init; }

    public PresentationStructure? Presentation { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}
