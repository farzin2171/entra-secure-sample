using EntraSample.Events.Domain.Entities;
using EntraSample.Events.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EntraSample.Events.Data.Seeding;

/// <summary>
/// Data layer: seeds six realistic programs at startup so the API is demonstrable immediately
/// (FR-018) — all three statuses and a mix of past and future dates, so ordering, filtering,
/// and state-conflict behavior are all visible without manual data entry. Seeding lives in the
/// Data layer, never in <c>Program.cs</c> (Constitution Article II).
/// </summary>
public class EventProgramSeeder
{
    private readonly ApplicationDbContext _context;

    /// <summary>Creates the seeder over the given context.</summary>
    /// <param name="context">The EF Core context, supplied by the Data layer's DI module.</param>
    public EventProgramSeeder(ApplicationDbContext context)
    {
        _context = context;
    }

    /// <summary>Seeds the catalogue if it is empty; otherwise does nothing.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await _context.EventPrograms.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;

        _context.EventPrograms.AddRange(
            BuildProgram(
                "Annual Insurance Innovation Conference",
                "Three days of keynotes, breakout sessions, and networking on the future of digital insurance.",
                "Toronto Convention Centre",
                1200, now.AddDays(60), now.AddDays(63), EventProgramStatus.Published),
            BuildProgram(
                "Cloud Architecture Workshop",
                "A hands-on workshop building a four-layer ASP.NET Core service from scratch.",
                "Montreal HQ, Room 2A",
                40, now.AddDays(30), now.AddDays(30).AddHours(7), EventProgramStatus.Published),
            BuildProgram(
                "Entra ID Integration Webinar",
                "How Phase 3 of this very sample secures an API and SPA with Microsoft Entra ID.",
                "Online",
                500, now.AddDays(21), now.AddDays(21).AddHours(1), EventProgramStatus.Draft),
            BuildProgram(
                "New Hire Training Day",
                "Orientation, tooling setup, and an introduction to the team's engineering standards.",
                "Quebec City Office",
                25, now.AddDays(14), now.AddDays(14).AddHours(8), EventProgramStatus.Draft),
            BuildProgram(
                "Community Meetup: .NET Nights",
                "Cancelled after the venue became unavailable — kept in the catalogue as a record.",
                "Montreal HQ, Lobby",
                80, now.AddDays(10), now.AddDays(10).AddHours(3), EventProgramStatus.Cancelled),
            BuildProgram(
                "Digital Insurance Summit 2025",
                "Last year's flagship summit, kept for the archive and to exercise date-descending ordering.",
                "Vancouver Harbour Centre",
                800, now.AddDays(-90), now.AddDays(-88), EventProgramStatus.Published));

        await _context.SaveChangesAsync(cancellationToken);
    }

    private static EventProgram BuildProgram(
        string title,
        string description,
        string location,
        int capacity,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        EventProgramStatus status)
    {
        // The factory rejects past start dates (FR-015 applies at creation), so seed data is
        // built the same way a coordinator would: create as a future draft, then use the
        // sanctioned domain behaviors to reschedule and transition it.
        var program = EventProgram.Create(
            title, description, location, capacity,
            DateTimeOffset.UtcNow.AddDays(365), DateTimeOffset.UtcNow.AddDays(366));

        program.UpdateDetails(title, description, location, capacity, startsAt, endsAt);

        switch (status)
        {
            case EventProgramStatus.Published:
                program.Publish();
                break;
            case EventProgramStatus.Cancelled:
                program.Cancel();
                break;
            case EventProgramStatus.Draft:
            default:
                break;
        }

        return program;
    }
}
