using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

internal static class Symbols
{
    public static bool AllDeclarationsArePartialClasses(
        INamedTypeSymbol symbol,
        CancellationToken ct
    )
    {
        if (symbol.DeclaringSyntaxReferences.IsEmpty)
        {
            return false;
        }

        foreach (var syntaxRef in symbol.DeclaringSyntaxReferences)
        {
            if (
                syntaxRef.GetSyntax(ct) is not ClassDeclarationSyntax syntax
                || !syntax.Modifiers.Any(SyntaxKind.PartialKeyword)
            )
            {
                return false;
            }
        }

        return true;
    }
}
