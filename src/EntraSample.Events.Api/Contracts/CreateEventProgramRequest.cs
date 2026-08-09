namespace EntraSample.Events.Api.Contracts;

/// <summary>
/// Api layer: the request body for creating an event program (FR-001). Domain entities never
/// cross the HTTP boundary (Constitution Article VII) — this DTO is mapped to the domain
/// factory inside the service call.
/// </summary>
/// <param name="Title">The display title. Required, at most 200 characters.</param>
/// <param name="Description">An optional longer description, at most 2000 characters.</param>
/// <param name="Location">Where the program takes place. Required, at most 200 characters.</param>
/// <param name="Capacity">How many attendees the program can hold, between 1 and 100000.</param>
/// <param name="StartsAt">When the program starts. Must not be in the past.</param>
/// <param name="EndsAt">When the program ends. Must be strictly after <paramref name="StartsAt"/>.</param>
public sealed record CreateEventProgramRequest(
    string Title,
    string? Description,
    string Location,
    int Capacity,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt);
