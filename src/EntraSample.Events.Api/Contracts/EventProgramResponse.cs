using EntraSample.Events.Domain.Entities;
using EntraSample.Events.Domain.Enums;

namespace EntraSample.Events.Api.Contracts;

/// <summary>
/// Api layer: the response shape for a single event program (FR-008). The one place the
/// domain entity is translated for the HTTP boundary (Constitution Article VII).
/// </summary>
/// <param name="Id">The program's unique identifier.</param>
/// <param name="Title">The display title.</param>
/// <param name="Description">The longer description, empty when none was given.</param>
/// <param name="Location">Where the program takes place.</param>
/// <param name="Capacity">How many attendees the program can hold.</param>
/// <param name="StartsAt">When the program starts.</param>
/// <param name="EndsAt">When the program ends.</param>
/// <param name="Status">The lifecycle status, serialized as <c>draft</c>, <c>published</c>, or <c>cancelled</c>.</param>
/// <param name="CreatedAt">When the program was created.</param>
/// <param name="UpdatedAt">When the program was last modified.</param>
public sealed record EventProgramResponse(
    Guid Id,
    string Title,
    string Description,
    string Location,
    int Capacity,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    EventProgramStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <summary>Maps a domain program to its response shape.</summary>
    /// <param name="program">The domain entity to translate.</param>
    public static EventProgramResponse FromDomain(EventProgram program) => new(
        program.Id,
        program.Title,
        program.Description,
        program.Location,
        program.Capacity,
        program.StartsAt,
        program.EndsAt,
        program.Status,
        program.CreatedAt,
        program.UpdatedAt);
}
