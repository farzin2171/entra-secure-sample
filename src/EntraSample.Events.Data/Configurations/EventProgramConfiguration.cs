using EntraSample.Events.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EntraSample.Events.Data.Configurations;

/// <summary>
/// Data layer: maps <see cref="EventProgram"/> to storage — key, maximum lengths mirroring the
/// domain invariants, and the status stored as its name rather than a number so seeded data
/// stays readable.
/// </summary>
public class EventProgramConfiguration : IEntityTypeConfiguration<EventProgram>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<EventProgram> builder)
    {
        builder.HasKey(program => program.Id);

        builder.Property(program => program.Title)
            .IsRequired()
            .HasMaxLength(EventProgram.TitleAndLocationMaxLength);

        builder.Property(program => program.Description)
            .HasMaxLength(EventProgram.DescriptionMaxLength);

        builder.Property(program => program.Location)
            .IsRequired()
            .HasMaxLength(EventProgram.TitleAndLocationMaxLength);

        builder.Property(program => program.Status)
            .HasConversion<string>()
            .HasMaxLength(20);
    }
}
