using Autofac;
using EntraSample.Events.Services.Authorization;
using EntraSample.Events.Services.Interfaces;

namespace EntraSample.Events.Services.Modules;

/// <summary>
/// Services layer: registers the Services assembly's types with Autofac (Constitution
/// Article V) — business services and the authorization context. Phase 3 changes exactly one
/// registration here: <see cref="AllowAllAuthorizationContext"/> becomes the claims-backed
/// implementation.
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
