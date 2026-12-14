namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

internal sealed class FieldNameSet
{
    private readonly HashSet<string> _reservedNames =
    [
        with(StringComparer.Ordinal),
        "source",
        "configure",
        "value",
    ];

    public Identifier Allocate(string baseName)
    {
        var baseStem = baseName.TrimStart('_');
        if (String.IsNullOrEmpty(baseStem))
        {
            baseStem = "field";
        }

        var candidate = $"_{baseStem}";
        var suffix = 1;
        while (!_reservedNames.Add(candidate))
        {
            candidate = $"_{baseStem}{suffix}";
            suffix += 1;
        }

        return new Identifier(candidate);
    }

    public void Forbid(string name)
    {
        _reservedNames.Add(name);
    }
}
