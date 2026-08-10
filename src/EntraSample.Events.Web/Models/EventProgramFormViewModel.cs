using System.ComponentModel.DataAnnotations;
using EntraSample.Events.Contracts;

namespace EntraSample.Events.Web.Models;

/// <summary>
/// Web layer: the one editor model shared by create and edit (FR-107, FR-108). Property names
/// deliberately match the request DTOs so the API's 400 <c>errors</c> dictionary copies into
/// <c>ModelState</c> by key and renders against the right fields with no translation (FR-112,
/// research R6) — <c>FormViewModelMappingTests</c> enforces the alignment in both directions.
/// The data annotations mirror the API's rules as a client-side hint only (FR-111); the API
/// remains the validation authority. Every property is nullable so an untouched form renders
/// empty fields rather than type defaults — <c>[Required]</c> restores each constraint.
/// </summary>
public sealed class EventProgramFormViewModel
{
    /// <summary>The display title. Required, at most 200 characters.</summary>
    [Required]
    [StringLength(200)]
    public string? Title { get; set; }

    /// <summary>An optional longer description, at most 2000 characters.</summary>
    [StringLength(2000)]
    public string? Description { get; set; }

    /// <summary>Where the program takes place. Required, at most 200 characters.</summary>
    [Required]
    [StringLength(200)]
    public string? Location { get; set; }

    /// <summary>How many attendees the program can hold, between 1 and 100000.</summary>
    [Required]
    [Range(1, 100000)]
    public int? Capacity { get; set; }

    /// <summary>When the program starts. Start-before-end is the API's call (FR-112).</summary>
    [Required]
    [Display(Name = "Starts")]
    public DateTimeOffset? StartsAt { get; set; }

    /// <summary>When the program ends.</summary>
    [Required]
    [Display(Name = "Ends")]
    public DateTimeOffset? EndsAt { get; set; }

    /// <summary>Pre-populates the editor with a program's current details (FR-108).</summary>
    /// <param name="program">The program as the API returned it.</param>
    public static EventProgramFormViewModel FromResponse(EventProgramResponse program) =>
        new()
        {
            Title = program.Title,
            Description = program.Description,
            Location = program.Location,
            Capacity = program.Capacity,
            StartsAt = program.StartsAt,
            EndsAt = program.EndsAt,
        };

    /// <summary>
    /// Maps the validated form onto the create request. Only call once the annotations have
    /// passed — the non-null assertions encode that contract.
    /// </summary>
    public CreateEventProgramRequest ToCreateRequest() =>
        new(Title!, Description, Location!, Capacity!.Value, StartsAt!.Value, EndsAt!.Value);

    /// <summary>
    /// Maps the validated form onto the update request (full replacement, FR-108). Only call
    /// once the annotations have passed — the non-null assertions encode that contract.
    /// </summary>
    public UpdateEventProgramRequest ToUpdateRequest() =>
        new(Title!, Description, Location!, Capacity!.Value, StartsAt!.Value, EndsAt!.Value);
}
