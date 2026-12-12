using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

namespace MontrealComputerPerformanceClub.Transmodel.Netex;

public sealed record MultilingualString(string Value, string? Lang = null);

public partial class PresentationStructure
{
    public string? Colour { get; init; }

    public string? ColourName { get; init; }

    public string? ColourSystem { get; init; }

    public string? BackgroundColour { get; init; }

    public string? TextColour { get; init; }

    public string? TextFont { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class ContactStructure
{
    public MultilingualString? ContactPerson { get; init; }

    public string? Email { get; init; }

    public string? Phone { get; init; }

    public string? Fax { get; init; }

    public Uri? Url { get; init; }

    public MultilingualString? FurtherDetails { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class LocationStructure
{
    public double? Longitude { get; init; }

    public double? Latitude { get; init; }

    public decimal? Precision { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public partial class KeyValueStructure
{
    public required string Key { get; init; }

    public required string Value { get; init; }

    public string? TypeOfKey { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}
