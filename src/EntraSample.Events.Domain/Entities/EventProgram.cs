using EntraSample.Events.Domain.Common;
using EntraSample.Events.Domain.Enums;
using EntraSample.Events.Domain.Exceptions;

namespace EntraSample.Events.Domain.Entities;

/// <summary>
/// Domain layer: a scheduled event the organization runs — the single aggregate root of
/// Phase 1. All setters are private; state changes flow through the static factory and the
/// behavior methods, so an invalid program cannot be constructed from anywhere in the
/// solution. This is the sample's central teaching point: the HTTP edge gives friendly error
/// messages, but the domain guarantees correctness.
/// </summary>
public class EventProgram : BaseEntity<Guid>
{
    /// <summary>The longest permitted title and location, in characters (FR-016).</summary>
    public const int TitleAndLocationMaxLength = 200;

    /// <summary>The longest permitted description, in characters (FR-016).</summary>
    public const int DescriptionMaxLength = 2000;

    /// <summary>The smallest permitted capacity (FR-016).</summary>
    public const int MinCapacity = 1;

    /// <summary>The largest permitted capacity (FR-016).</summary>
    public const int MaxCapacity = 100000;

    private EventProgram()
    {
        // EF Core materialization only; domain code uses the Create factory.
    }

    /// <summary>The program's display title. Never blank, at most 200 characters.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>An optional longer description, at most 2000 characters.</summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>Where the program takes place. Never blank, at most 200 characters.</summary>
    public string Location { get; private set; } = string.Empty;

    /// <summary>How many attendees the program can hold, between 1 and 100000.</summary>
    public int Capacity { get; private set; }

    /// <summary>When the program starts. Not in the past at creation time (FR-015).</summary>
    public DateTimeOffset StartsAt { get; private set; }

    /// <summary>When the program ends. Always strictly after <see cref="StartsAt"/> (FR-014).</summary>
    public DateTimeOffset EndsAt { get; private set; }

    /// <summary>The lifecycle status governing which changes are permitted.</summary>
    public EventProgramStatus Status { get; private set; }

    /// <summary>When the program was created (FR-004). Immutable.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the program was last modified (FR-004). Advances on every successful mutation.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>
    /// Creates a new program as a draft (FR-001..FR-003), enforcing every field invariant
    /// (FR-014..FR-016) including that the start date is not in the past.
    /// </summary>
    /// <param name="title">The display title.</param>
    /// <param name="description">An optional longer description.</param>
    /// <param name="location">Where the program takes place.</param>
    /// <param name="capacity">How many attendees the program can hold.</param>
    /// <param name="startsAt">When the program starts.</param>
    /// <param name="endsAt">When the program ends.</param>
    /// <returns>The new draft program with creation and modification timestamps set.</returns>
    /// <exception cref="DomainException">One or more fields violate an invariant; the exception names them.</exception>
    public static EventProgram Create(
        string title,
        string? description,
        string location,
        int capacity,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt)
    {
        ValidateDetails(title, description, location, capacity, startsAt, endsAt, rejectPastStart: true);

        var now = DateTimeOffset.UtcNow;

        return new EventProgram
        {
            Id = Guid.NewGuid(),
            Title = title,
            Description = description ?? string.Empty,
            Location = location,
            Capacity = capacity,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Status = EventProgramStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>
    /// Replaces the editable details of a program that is not cancelled (FR-009). Field
    /// invariants are re-enforced, except that a start date in the past is permitted — the
    /// program may already be underway (FR-015 applies at creation only).
    /// </summary>
    /// <param name="title">The new display title.</param>
    /// <param name="description">The new optional description.</param>
    /// <param name="location">The new location.</param>
    /// <param name="capacity">The new capacity.</param>
    /// <param name="startsAt">The new start date.</param>
    /// <param name="endsAt">The new end date.</param>
    /// <exception cref="ConflictException">The program is cancelled and therefore read-only.</exception>
    /// <exception cref="DomainException">One or more fields violate an invariant; the exception names them.</exception>
    public void UpdateDetails(
        string title,
        string? description,
        string location,
        int capacity,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt)
    {
        if (Status == EventProgramStatus.Cancelled)
        {
            throw new ConflictException("A cancelled program is read-only and cannot be edited.");
        }

        ValidateDetails(title, description, location, capacity, startsAt, endsAt, rejectPastStart: false);

        Title = title;
        Description = description ?? string.Empty;
        Location = location;
        Capacity = capacity;
        StartsAt = startsAt;
        EndsAt = endsAt;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Transitions a draft program to published (FR-010).</summary>
    /// <exception cref="ConflictException">The program is not a draft (FR-012).</exception>
    public void Publish()
    {
        if (Status != EventProgramStatus.Draft)
        {
            throw new ConflictException($"Only a draft program can be published; this program is {Status}.");
        }

        Status = EventProgramStatus.Published;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Transitions a draft or published program to cancelled (FR-011). The program remains
    /// visible in the catalogue but becomes read-only.
    /// </summary>
    /// <exception cref="ConflictException">The program is already cancelled (FR-012).</exception>
    public void Cancel()
    {
        if (Status == EventProgramStatus.Cancelled)
        {
            throw new ConflictException("This program is already cancelled.");
        }

        Status = EventProgramStatus.Cancelled;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static void ValidateDetails(
        string title,
        string? description,
        string location,
        int capacity,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        bool rejectPastStart)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(title))
        {
            errors[nameof(Title)] = ["Title must not be blank."];
        }
        else if (title.Length > TitleAndLocationMaxLength)
        {
            errors[nameof(Title)] = [$"Title must not exceed {TitleAndLocationMaxLength} characters."];
        }

        if (description is not null && description.Length > DescriptionMaxLength)
        {
            errors[nameof(Description)] = [$"Description must not exceed {DescriptionMaxLength} characters."];
        }

        if (string.IsNullOrWhiteSpace(location))
        {
            errors[nameof(Location)] = ["Location must not be blank."];
        }
        else if (location.Length > TitleAndLocationMaxLength)
        {
            errors[nameof(Location)] = [$"Location must not exceed {TitleAndLocationMaxLength} characters."];
        }

        if (capacity is < MinCapacity or > MaxCapacity)
        {
            errors[nameof(Capacity)] = [$"Capacity must be between {MinCapacity} and {MaxCapacity}."];
        }

        if (endsAt <= startsAt)
        {
            const string dateOrderMessage = "End date must be strictly after the start date.";
            errors[nameof(StartsAt)] = [dateOrderMessage];
            errors[nameof(EndsAt)] = [dateOrderMessage];
        }
        else if (rejectPastStart && startsAt < DateTimeOffset.UtcNow)
        {
            errors[nameof(StartsAt)] = ["Start date must not be in the past."];
        }

        if (errors.Count > 0)
        {
            throw new DomainException("One or more event program details are invalid.", errors);
        }
    }
}
