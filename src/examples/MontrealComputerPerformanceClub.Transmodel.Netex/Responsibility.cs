using MontrealComputerPerformanceClub.EnterpriseBuilderFactory;

namespace MontrealComputerPerformanceClub.Transmodel.Netex;

public abstract class EntityStructure
{
    public string? Id { get; init; }

    public virtual string NameOfClass
    {
        get { return GetType().Name; }
    }
}

public abstract class EntityInVersionStructure : EntityStructure
{
    public IReadOnlyList<ValidBetween> ValidBetween { get; init; } = [];

    public string? DataSourceRef { get; init; }

    public DateTimeOffset? Created { get; init; }

    public DateTimeOffset? Changed { get; init; }

    public string? Version { get; init; }
}

/// <summary>
/// An entity that only exists inside another one, which gives it its responsibility.
/// </summary>
public abstract class VersionedChildStructure : EntityInVersionStructure;

public abstract class DataManagedObjectStructure : EntityInVersionStructure
{
    public IReadOnlyList<KeyValueStructure> KeyList { get; init; } = [];

    public string? BrandingRef { get; init; }

    public string? ResponsibilitySetRef { get; init; }
}

public abstract class ValidityCondition : DataManagedObjectStructure
{
    public MultilingualString? Name { get; init; }

    public MultilingualString? Description { get; init; }
}

public partial class ValidBetween : ValidityCondition
{
    public DateTimeOffset? FromDate { get; init; }

    public DateTimeOffset? ToDate { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}
