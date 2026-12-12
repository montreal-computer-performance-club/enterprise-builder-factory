using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

namespace MontrealComputerPerformanceClub.Transmodel.Netex;

public abstract class GroupOfEntities : DataManagedObjectStructure
{
    public MultilingualString? Name { get; init; }

    public MultilingualString? ShortName { get; init; }

    public MultilingualString? Description { get; init; }

    public string? PrivateCode { get; init; }
}

public abstract class GroupOfPoints : GroupOfEntities
{
    public IReadOnlyList<string> Members { get; init; } = [];
}

public abstract class Zone : GroupOfPoints
{
    public SimplePoint? Centroid { get; init; }

    public string? ParentZoneRef { get; init; }
}

public abstract class Place : Zone;

public abstract class AddressablePlace : Place
{
    public Uri? Url { get; init; }

    public Uri? Image { get; init; }
}

public partial class SimplePoint : EntityInVersionStructure
{
    public MultilingualString? Name { get; init; }

    public LocationStructure? Location { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}

public abstract class Point : DataManagedObjectStructure
{
    public MultilingualString? Name { get; init; }

    public LocationStructure? Location { get; init; }

    public string? PointNumber { get; init; }
}

public abstract class LinkSequence : DataManagedObjectStructure
{
    public MultilingualString? Name { get; init; }

    public MultilingualString? ShortName { get; init; }

    public MultilingualString? Description { get; init; }

    public decimal? Distance { get; init; }

    public string? PrivateCode { get; init; }
}

public abstract class PointInLinkSequence : VersionedChildStructure
{
    public int? Order { get; init; }

    public string? LinkSequenceRef { get; init; }

    public MultilingualString? Description { get; init; }
}

public abstract class Assignment : DataManagedObjectStructure
{
    public int? Order { get; init; }

    public MultilingualString? Name { get; init; }

    public MultilingualString? Description { get; init; }
}
