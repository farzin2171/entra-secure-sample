using Autofac;
using EntraSample.Events.Data.Repositories.Database;
using EntraSample.Events.Data.Repositories.Interfaces;
using EntraSample.Events.Data.Seeding;
using Microsoft.EntityFrameworkCore;

namespace EntraSample.Events.Data.Modules;

/// <summary>
/// Data layer: registers the Data assembly's services — the EF Core context and every
/// repository — with Autofac (Constitution Article V). Keeping the
/// <see cref="ApplicationDbContext"/> registration here, rather than in <c>Program.cs</c>,
/// is what contains the context inside this assembly (Article II).
/// </summary>
public sealed class RepositoryModule : Module
{
    private readonly string _databaseName;

    /// <summary>Creates the module.</summary>
    /// <param name="databaseName">
    /// The InMemory database name. The API host uses one fixed name; integration tests pass a
    /// unique name per test class for isolation.
    /// </param>
    public RepositoryModule(string databaseName = "EntraSampleEvents")
    {
        _databaseName = databaseName;
    }

    /// <inheritdoc />
    protected override void Load(ContainerBuilder builder)
    {
        builder.Register(_ =>
            {
                var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseInMemoryDatabase(_databaseName)
                    .Options;

                return new ApplicationDbContext(options);
            })
            .AsSelf()
            .InstancePerLifetimeScope();

        builder.RegisterType<EventProgramRepository>()
            .As<IEventProgramRepository>()
            .InstancePerLifetimeScope();

        builder.RegisterType<EventProgramSeeder>()
            .AsSelf()
            .InstancePerLifetimeScope();
    }
}
