using System.Reflection;
using FluentAssertions;
using NetArchTest.Rules;

namespace EntraSample.Events.ArchitectureTests;

/// <summary>
/// Constitution Article I addendum: `Contracts` is the wire format and nothing more — data
/// shapes and enums only, no behaviour, no dependency on any other project or framework, and
/// referenced only by the two sides of the HTTP boundary (Api and Client; Web sees the types
/// through Client). A server-internal assembly leaning on Contracts fails the build.
/// </summary>
public class ContractsRules
{
    /// <summary>
    /// Members the compiler synthesizes for records and enums; their bodies are generated
    /// plumbing, not behaviour, so the no-method-bodies rule ignores them.
    /// </summary>
    private static readonly string[] SynthesizedMemberNames =
    [
        "Equals",
        "GetHashCode",
        "ToString",
        "Deconstruct",
        "PrintMembers",
        "<Clone>$",
        "CompareTo",
        "HasFlag",
        "GetTypeCode",
    ];

    [Fact]
    public void ContractsAssembly_ReferencesNoProjectOrFrameworkAssembly()
    {
        var referenced = AssemblyCatalogue.Contracts.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .ToArray();

        referenced.Should().NotContain(
            name => name.StartsWith("EntraSample.", StringComparison.Ordinal),
            "Contracts must not reference any other project (Article I addendum)");
        referenced.Should().NotContain(
            name => name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                 || name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal),
            "Contracts must not reference EF Core or ASP.NET Core (Article I addendum)");
    }

    [Fact]
    public void ContractsTypes_CarryNoBehaviour()
    {
        var offenders = AssemblyCatalogue.Contracts.GetTypes()
            .Where(type => !type.IsEnum)
            .SelectMany(type => type.GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(method => !method.IsSpecialName) // property/init accessors, operators
            .Where(method => !SynthesizedMemberNames.Contains(method.Name))
            .Select(method => $"{method.DeclaringType!.Name}.{method.Name}")
            .ToArray();

        offenders.Should().BeEmpty(
            "Contracts holds data shapes and enums only — behaviour belongs in Domain or the " +
            "consuming layer (Article I addendum)");
    }

    [Fact]
    public void ServerInternalAssemblies_DoNotDependOnContracts()
    {
        // Only the two sides of the HTTP boundary may reference the wire format. Domain,
        // Services, and Data staying clean is what keeps Contracts a wire format rather than
        // a second domain model. (Web consumes the types transitively through Client — its
        // own project reference list is exactly Client; see WebLayerRules.)
        var result = Types.InAssemblies(
            [
                AssemblyCatalogue.Domain,
                AssemblyCatalogue.Services,
                AssemblyCatalogue.Data,
            ])
            .ShouldNot()
            .HaveDependencyOn("EntraSample.Events.Contracts")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "only Api and Client may reference Contracts (Article I addendum); " +
            $"offending types: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}
