namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

/// <summary>
/// What Build does with a null where the model declares a property.
/// </summary>
internal enum NullHandling
{
    Accept,

    // The type is one the compiler cannot tell to be non-nullable, such as a type parameter.
    Suppress,
    Throw,

    // A collection, which is built empty.
    Empty,
}
