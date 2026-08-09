using FluentAssertions;
using NetArchTest.Rules;

namespace EntraSample.Events.ArchitectureTests;

/// <summary>
/// Constitution Article II / VI: <c>ApplicationDbContext</c> may be constructed, injected, or
/// referenced only inside the Data assembly. Any reference from Domain, Services, or Api is a
/// build failure, not a review comment.
/// </summary>
public class DbContextContainmentTests
{
    private const string DbContextFullName = "EntraSample.Events.Data.ApplicationDbContext";

    [Theory]
    [InlineData("EntraSample.Events.Domain")]
    [InlineData("EntraSample.Events.Services")]
    [InlineData("EntraSample.Events.Api")]
    public void ApplicationDbContext_IsNotReferencedOutsideTheDataAssembly(string assemblyName)
    {
        var assembly = AssemblyCatalogue.ByName(assemblyName);

        var result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOn(DbContextFullName)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"no type in {assemblyName} may reference ApplicationDbContext (Article II); " +
            $"offending types: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}
