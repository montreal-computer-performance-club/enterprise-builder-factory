namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

/// <summary>
/// How a setter tells whether it changes the property.
/// </summary>
internal enum ChangeCheck
{
    Always,
    Operator,
    SingleBits,
    DoubleBits,
    NullableSingleBits,
    NullableDoubleBits,
}
