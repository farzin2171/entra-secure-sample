using Autofac;
using EntraSample.Events.Services.Authorization;
using EntraSample.Events.Services.Interfaces;

namespace EntraSample.Events.Services.Modules;

/// <summary>
/// Services layer: registers the Services assembly's types with Autofac (Constitution
/// Article V) — business services and the default, permissive authorization context. Phase 3
/// overrides <see cref="AllowAllAuthorizationContext"/> with a claims-backed implementation, but
/// from the Api project's own composition root, not by editing this module — see research.md R2
/// for why (the claims-backed implementation depends on <c>IHttpContextAccessor</c>, an
/// ASP.NET Core concept this project has no reference to).
/// </summary>
public sealed class ServiceModule : Module
{
    /// <inheritdoc />
    protected override void Load(ContainerBuilder builder)
    {
        builder.RegisterType<AllowAllAuthorizationContext>()
            .As<IEventProgramAuthorizationContext>()
            .InstancePerLifetimeScope();

        builder.RegisterType<EventProgramService>()
            .As<IEventProgramService>()
            .InstancePerLifetimeScope();
    }
}
