using Microsoft.CodeAnalysis.CSharp;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

internal readonly struct Identifier(string name) : IEquatable<Identifier>
{
    public string Name { get; } = name;

    public bool Equals(Identifier other)
    {
        return StringComparer.Ordinal.Equals(Name, other.Name);
    }

    public override bool Equals(object? obj)
    {
        return obj is Identifier other && Equals(other);
    }

    public override int GetHashCode()
    {
        return Name.GetHashCode();
    }

    public static bool operator ==(Identifier left, Identifier right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(Identifier left, Identifier right)
    {
        return !left.Equals(right);
    }

    public override string ToString()
    {
        return SyntaxFacts.GetKeywordKind(Name) switch
        {
            SyntaxKind.None => Name,
            _ => $"@{Name}",
        };
    }
}
