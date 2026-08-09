using FluentAssertions;
using Microsoft.AspNetCore.Mvc;

namespace EntraSample.Events.ArchitectureTests;

/// <summary>
/// Constitution Article IV / VI: controllers inject service interfaces only. A controller
/// constructor parameter whose type name ends in <c>Repository</c>, or that is
/// <c>ApplicationDbContext</c>, fails the build.
/// </summary>
public class ControllerInjectionTests
{
    [Fact]
    public void Controllers_DoNotInjectRepositoriesOrTheDbContext()
    {
        var controllerTypes = AssemblyCatalogue.Api.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract);

        var offendingParameters = controllerTypes
            .SelectMany(type => type.GetConstructors())
            .SelectMany(constructor => constructor.GetParameters())
            .Where(parameter =>
                parameter.ParameterType.Name.EndsWith("Repository", StringComparison.Ordinal) ||
                parameter.ParameterType.Name == "ApplicationDbContext")
            .Select(parameter => $"{parameter.Member.DeclaringType?.Name}({parameter.ParameterType.Name} {parameter.Name})")
            .ToList();

        offendingParameters.Should().BeEmpty(
            "controllers must depend on service interfaces only (Article IV)");
    }
}
