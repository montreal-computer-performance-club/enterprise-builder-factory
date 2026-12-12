using System.Collections.Frozen;
using System.Collections.Immutable;
using MontrealComputerPerformanceClub.Transmodel.Netex;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Tests.Netex;

public partial class TransportNetworkHub
{
    public required string Id { get; init; }

    public IReadOnlyList<Quay> Quays { get; init; } = [];

    public Quay[]? ArrayQuays { get; init; }

    public ImmutableArray<Quay> ImmutableQuays { get; init; }

    public ImmutableArray<Quay>? NullableImmutableQuays { get; init; }

    public ImmutableList<Quay>? ImmutableListQuays { get; init; }

    public FrozenSet<Quay>? FrozenQuays { get; init; }

    public IReadOnlyDictionary<string, Quay>? QuaysByCode { get; init; }

    public FrozenDictionary<string, Quay>? FrozenQuaysByCode { get; init; }

    public ImmutableDictionary<string, Quay>? ImmutableQuaysByCode { get; init; }

    public IReadOnlyList<string>? Tags { get; init; }

    public IList<string>? MutableTags { get; init; }

    public ImmutableArray<string> ImmutableTags { get; init; }

    public FrozenSet<string>? FrozenTags { get; init; }

    public FrozenDictionary<string, int>? ZoneFares { get; init; }

    public IDictionary<string, string>? Metadata { get; init; }

    public IReadOnlyList<Quay>? Source { get; init; }

    [EnterpriseBuilder]
    public partial class Builder;
}
