using Microsoft.CodeAnalysis;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

internal enum BuildSupport
{
    None,
    Generated,
    Declared,
}

internal static class BuildSupportExtensions
{
    extension(BuildSupport)
    {
        public static BuildSupport Resolve(
            INamedTypeSymbol builderSymbol,
            INamedTypeSymbol modelSymbol,
            Compilation compilation
        )
        {
            var declaredBuildMembers = builderSymbol.GetMembers(Constants.BuildMethodName);
            if (!declaredBuildMembers.IsEmpty)
            {
                // The builder brings its own Build; it stands in for the generated one when it has
                // the same shape.
                foreach (var member in declaredBuildMembers)
                {
                    if (
                        member
                            is IMethodSymbol
                            {
                                IsStatic: false,
                                IsGenericMethod: false,
                                DeclaredAccessibility: Accessibility.Public,
                                Parameters.IsEmpty: true
                            } method
                        && SymbolEqualityComparer.Default.Equals(method.ReturnType, modelSymbol)
                    )
                    {
                        return BuildSupport.Declared;
                    }
                }

                return BuildSupport.None;
            }

            if (modelSymbol.IsStatic || modelSymbol.IsAbstract)
            {
                return BuildSupport.None;
            }

            // A model property named Build becomes a builder property of that name.
            for (
                var current = modelSymbol;
                current is not null && current.SpecialType != SpecialType.System_Object;
                current = current.BaseType
            )
            {
                foreach (var member in current.GetMembers(Constants.BuildMethodName))
                {
                    if (member is IPropertySymbol)
                    {
                        return BuildSupport.None;
                    }
                }
            }

            IMethodSymbol? constructor = null;
            foreach (var candidate in modelSymbol.InstanceConstructors)
            {
                if (
                    candidate.Parameters.IsEmpty
                    && compilation.IsSymbolAccessibleWithin(candidate, builderSymbol)
                )
                {
                    constructor = candidate;
                    break;
                }
            }

            if (constructor is null)
            {
                return BuildSupport.None;
            }

            foreach (var attribute in constructor.GetAttributes())
            {
                if (
                    attribute.AttributeClass
                        is { Name: "SetsRequiredMembersAttribute" } attributeClass
                    && String.Equals(
                        attributeClass.ContainingNamespace.ToDisplayString(),
                        "System.Diagnostics.CodeAnalysis",
                        StringComparison.Ordinal
                    )
                )
                {
                    return BuildSupport.Generated;
                }
            }

            // An object initializer has to set every required member, and the generated one only sets
            // the properties the builder exposes.
            for (
                var current = modelSymbol;
                current is not null && current.SpecialType != SpecialType.System_Object;
                current = current.BaseType
            )
            {
                foreach (var member in current.GetMembers())
                {
                    switch (member)
                    {
                        case IFieldSymbol { IsRequired: true }:
                        case IPropertySymbol { IsRequired: true } property
                            when !BuildSupport.IsBuildableProperty(
                                property,
                                builderSymbol,
                                compilation
                            ):
                            return BuildSupport.None;
                    }
                }
            }

            return BuildSupport.Generated;
        }

        internal static bool IsBuildableProperty(
            IPropertySymbol property,
            INamedTypeSymbol builderSymbol,
            Compilation compilation
        )
        {
            if (
                property.DeclaredAccessibility
                is not (Accessibility.Public or Accessibility.Internal)
            )
            {
                return false;
            }

            var getter = ResolveGetter(property);
            var setter = ResolveSetter(property);

            if (getter is null || setter is not { IsInitOnly: true })
            {
                return false;
            }

            return compilation.IsSymbolAccessibleWithin(getter, builderSymbol)
                && compilation.IsSymbolAccessibleWithin(setter, builderSymbol);
        }
    }

    private static IMethodSymbol? ResolveGetter(IPropertySymbol property)
    {
        for (var current = property; current is not null; current = current.OverriddenProperty)
        {
            if (current.GetMethod is { } getter)
            {
                return getter;
            }
        }

        return null;
    }

    private static IMethodSymbol? ResolveSetter(IPropertySymbol property)
    {
        for (var current = property; current is not null; current = current.OverriddenProperty)
        {
            if (current.SetMethod is { } setter)
            {
                return setter;
            }
        }

        return null;
    }
}
