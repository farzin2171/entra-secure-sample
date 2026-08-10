using System.Reflection;

namespace EntraSample.Events.ArchitectureTests;

/// <summary>
/// Resolves the seven solution assemblies under test by loading them through a type each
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
    public static Assembly Api => typeof(Events.Api.Controllers.EventProgramsController).Assembly;

    /// <summary>The Contracts assembly (shared wire-format DTOs — Article I addendum).</summary>
    public static Assembly Contracts => typeof(Events.Contracts.EventProgramResponse).Assembly;

    /// <summary>The Client assembly (typed HTTP client over the API).</summary>
    public static Assembly Client => typeof(Events.Client.ApiResult).Assembly;

    /// <summary>The Web assembly (MVC front end; reaches data only through Client).</summary>
    public static Assembly Web => typeof(Events.Web.Security.IUserPermissions).Assembly;

    /// <summary>Looks an assembly up by its simple name.</summary>
    public static Assembly ByName(string assemblyName) => assemblyName switch
    {
        "EntraSample.Events.Domain" => Domain,
        "EntraSample.Events.Data" => Data,
        "EntraSample.Events.Services" => Services,
        "EntraSample.Events.Api" => Api,
        "EntraSample.Events.Contracts" => Contracts,
        "EntraSample.Events.Client" => Client,
        "EntraSample.Events.Web" => Web,
        _ => throw new ArgumentOutOfRangeException(nameof(assemblyName), assemblyName, "Unknown assembly."),
    };
}
