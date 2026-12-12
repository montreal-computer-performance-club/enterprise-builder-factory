using System.Diagnostics.CodeAnalysis;
using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

namespace MontrealComputerPerformanceClub.Transmodel.Netex;

public abstract class Organisation : DataManagedObjectStructure
{
    public string? PublicCode { get; init; }

    public string? PrivateCode { get; init; }

    public string? CompanyNumber { get; init; }

    public MultilingualString? Name { get; init; }

    public MultilingualString? ShortName { get; init; }

    public MultilingualString? LegalName { get; init; }

    public MultilingualString? TradingName { get; init; }

    public MultilingualString? Description { get; init; }

    public ContactStructure? ContactDetails { get; init; }
}

public abstract class TransportOrganisation : Organisation
{
    public AllPublicTransportModesEnumeration? PrimaryMode { get; init; }

    public ContactStructure? CustomerServiceContactDetails { get; init; }
}

[SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Justification = "The name of the element in the NeTEx schema."
)]
public partial class Operator : TransportOrganisation
{
    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class Authority : TransportOrganisation
{
    [EnterpriseBuilder]
    public partial class Builder;
}
