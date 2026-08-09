namespace EntraSample.Events.Api.Contracts;

/// <summary>
/// Api layer: the request body for replacing a program's editable details (FR-009). Same field
/// constraints as creation, except a start date in the past is permitted — the program may
/// already be underway (FR-015 applies at creation only). Domain entities never cross the HTTP
/// boundary (Constitution Article VII).
/// </summary>
/// <param name="Title">The new display title. Required, at most 200 characters.</param>
/// <param name="Description">The new optional description, at most 2000 characters.</param>
/// <param name="Location">The new location. Required, at most 200 characters.</param>
/// <param name="Capacity">The new capacity, between 1 and 100000.</param>
/// <param name="StartsAt">The new start date. May be in the past on update.</param>
/// <param name="EndsAt">The new end date. Must be strictly after <paramref name="StartsAt"/>.</param>
public sealed record UpdateEventProgramRequest(
    string Title,
    string? Description,
    string Location,
    int Capacity,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt);
