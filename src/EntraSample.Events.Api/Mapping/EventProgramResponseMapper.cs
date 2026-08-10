using EntraSample.Events.Contracts;
using EntraSample.Events.Domain.Entities;
using EntraSample.Events.Domain.Enums;

namespace EntraSample.Events.Api.Mapping;

/// <summary>
/// Api layer: the one place the domain entity is translated for the HTTP boundary
/// (Constitution Article VII). Lives in the Api project because Contracts references no other
/// assembly (Article I addendum) — the wire shapes cannot know about the domain, so the Api
/// carries the mapping instead.
/// </summary>
public static class EventProgramResponseMapper
{
    /// <summary>Maps a domain program to its response shape.</summary>
    /// <param name="program">The domain entity to translate.</param>
    public static EventProgramResponse ToResponse(EventProgram program) => new(
        program.Id,
        program.Title,
        program.Description,
        program.Location,
        program.Capacity,
        program.StartsAt,
        program.EndsAt,
        ToDto(program.Status),
        program.CreatedAt,
        program.UpdatedAt);

    /// <summary>
    /// Maps the domain status to its wire-format twin. An exhaustive switch, not a cast, so a
    /// new domain status is a compile-time error here rather than a silently misdrawn badge.
    /// </summary>
    /// <param name="status">The domain status to translate.</param>
    public static EventProgramStatusDto ToDto(EventProgramStatus status) => status switch
    {
        EventProgramStatus.Draft => EventProgramStatusDto.Draft,
        EventProgramStatus.Published => EventProgramStatusDto.Published,
        EventProgramStatus.Cancelled => EventProgramStatusDto.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown event program status."),
    };
}
