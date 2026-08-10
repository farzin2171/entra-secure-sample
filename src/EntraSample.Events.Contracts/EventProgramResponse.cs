namespace EntraSample.Events.Contracts;

/// <summary>
/// Contracts layer: the response shape for a single event program (FR-008). The wire-format
/// twin of the domain entity; the Api project maps between the two (Constitution Article VII,
/// Article I addendum — Contracts references no other assembly).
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
    EventProgramStatusDto Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
