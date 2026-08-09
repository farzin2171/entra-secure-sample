using EntraSample.Events.Api.Contracts;
using EntraSample.Events.Domain.Entities;
using FluentValidation;

namespace EntraSample.Events.Api.Validation;

/// <summary>
/// Api layer: validates <see cref="CreateEventProgramRequest"/> at the HTTP edge, mirroring
/// FR-014..FR-016 so callers get a friendly 400 naming each failing field before the request
/// reaches the service. The domain re-enforces the same invariants (defense in depth) — the
/// edge validates for helpfulness, the domain guarantees correctness. Creation additionally
/// rejects a start date in the past (FR-015 applies at creation only).
/// </summary>
public sealed class CreateEventProgramRequestValidator : AbstractValidator<CreateEventProgramRequest>
{
    /// <summary>Creates the validator with the FR-014..FR-016 rulebook.</summary>
    public CreateEventProgramRequestValidator()
    {
        const string dateOrderMessage = "End date must be strictly after the start date.";

        RuleFor(request => request.Title)
            .Must(title => !string.IsNullOrWhiteSpace(title))
            .WithMessage("Title must not be blank.")
            .MaximumLength(EventProgram.TitleAndLocationMaxLength);

        RuleFor(request => request.Description)
            .MaximumLength(EventProgram.DescriptionMaxLength);

        RuleFor(request => request.Location)
            .Must(location => !string.IsNullOrWhiteSpace(location))
            .WithMessage("Location must not be blank.")
            .MaximumLength(EventProgram.TitleAndLocationMaxLength);

        RuleFor(request => request.Capacity)
            .InclusiveBetween(EventProgram.MinCapacity, EventProgram.MaxCapacity);

        RuleFor(request => request.StartsAt)
            .LessThan(request => request.EndsAt)
            .WithMessage(dateOrderMessage)
            .Must(startsAt => startsAt >= DateTimeOffset.UtcNow)
            .WithMessage("Start date must not be in the past.");

        RuleFor(request => request.EndsAt)
            .GreaterThan(request => request.StartsAt)
            .WithMessage(dateOrderMessage);
    }
}
