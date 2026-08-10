using Autofac;
using EntraSample.Events.Web.Security;

namespace EntraSample.Events.Web.Modules;

/// <summary>
/// Web layer: Autofac registrations for web-layer services (Constitution Article V). The typed
/// API client is registered separately through <c>AddEventProgramApiClient</c> because
/// <c>IHttpClientFactory</c> lives in <c>IServiceCollection</c> (research R9).
/// </summary>
public sealed class WebModule : Module
{
    /// <summary>Registers the web layer's services.</summary>
    /// <param name="builder">The container builder to register into.</param>
    protected override void Load(ContainerBuilder builder)
    {
        // Phase 3 swaps this single registration for a claims-backed implementation.
        builder.RegisterType<AllowAllUserPermissions>()
            .As<IUserPermissions>()
            .InstancePerLifetimeScope();
    }
}
