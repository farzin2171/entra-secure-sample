using FluentAssertions;
using NetArchTest.Rules;

namespace EntraSample.Events.ArchitectureTests;

/// <summary>
/// Constitution Article I / VI: the Domain layer references nothing. A Domain type depending
/// on the Data, Services, or Api assembly fails the build.
/// </summary>
public class DomainIsolationTests
{
    [Fact]
    public void DomainTypes_DependOnNoOtherProjectAssembly()
    {
        var result = Types.InAssembly(AssemblyCatalogue.Domain)
            .ShouldNot()
            .HaveDependencyOnAny(
                "EntraSample.Events.Data",
                "EntraSample.Events.Services",
                "EntraSample.Events.Api")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "Domain must not depend on any other project (Article I); " +
            $"offending types: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}
