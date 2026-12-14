using Microsoft.CodeAnalysis;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

internal static class Constants
{
    public const string AttributeNamespace =
        "MontrealComputerPerformanceClub.EnterpriseBuilderFactory";
    public const string AttributeName = "EnterpriseBuilderAttribute";
    public const string ListBuilderQualifiedName = $"global::{AttributeNamespace}.ListBuilder";
    public const string DictionaryBuilderQualifiedName =
        $"global::{AttributeNamespace}.DictionaryBuilder";

    public const string InfrastructureNamespace =
        "MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Infrastructure";
    public const string EnterpriseBuilderInterfaceName = "IEnterpriseBuilder";
    public const string BuilderCollectionsQualifiedName =
        $"global::{InfrastructureNamespace}.BuilderCollections";

    public const string BuildMethodName = "Build";

    public static readonly SymbolDisplayFormat TypeDisplayFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions
                | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier
        );
}
