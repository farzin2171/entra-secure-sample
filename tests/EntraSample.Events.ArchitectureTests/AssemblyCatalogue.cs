using System.Reflection;

namespace EntraSample.Events.ArchitectureTests;

/// <summary>
/// Resolves the four solution assemblies under test by loading them through a type each
/// assembly is guaranteed to contain, so the architecture rules always inspect the freshly
/// built binaries.
/// </summary>
public static class AssemblyCatalogue
{
    /// <summary>The Domain assembly (innermost layer — no outward dependencies).</summary>
    public static Assembly Domain => typeof(Events.Domain.Common.BaseEntity<>).Assembly;

    /// <summary>The Data assembly (repositories, EF Core, ApplicationDbContext).</summary>
    public static Assembly Data => typeof(Events.Data.ApplicationDbContext).Assembly;

    /// <summary>The Services assembly (all business logic).</summary>
    public static Assembly Services =>
        typeof(Events.Services.Authorization.IEventProgramAuthorizationContext).Assembly;

    /// <summary>The Api assembly (controllers, endpoints, DI composition).</summary>
    public static Assembly Api => typeof(Program).Assembly;

    /// <summary>Looks an assembly up by its simple name.</summary>
    public static Assembly ByName(string assemblyName) => assemblyName switch
    {
        "EntraSample.Events.Domain" => Domain,
        "EntraSample.Events.Data" => Data,
        "EntraSample.Events.Services" => Services,
        "EntraSample.Events.Api" => Api,
        _ => throw new ArgumentOutOfRangeException(nameof(assemblyName), assemblyName, "Unknown assembly."),
    };
}
