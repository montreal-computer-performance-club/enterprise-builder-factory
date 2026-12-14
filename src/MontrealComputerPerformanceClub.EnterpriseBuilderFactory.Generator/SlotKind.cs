namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

internal enum SlotKind
{
    // Not a slot: the builder holds the value itself.
    Scalar,

    // A model that has a builder of its own.
    Object,
    List,
    Dictionary,
}
