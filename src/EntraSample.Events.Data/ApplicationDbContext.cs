using EntraSample.Events.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EntraSample.Events.Data;

/// <summary>
/// Data layer: the EF Core context for the events catalogue. Constructed, injected, and
/// referenced only inside this assembly (Constitution Article II) — everything above it works
/// through repository interfaces.
/// </summary>
public class ApplicationDbContext : DbContext
{
    /// <summary>Creates the context with the options supplied by the Data layer's DI module.</summary>
    /// <param name="options">The configured context options (InMemory provider in Phase 1).</param>
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    /// <summary>The event programs catalogue.</summary>
    public DbSet<EventProgram> EventPrograms => Set<EventProgram>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
