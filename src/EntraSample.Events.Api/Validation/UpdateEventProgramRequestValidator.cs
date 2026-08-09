using EntraSample.Events.Api.Contracts;
using EntraSample.Events.Domain.Entities;
using FluentValidation;

namespace EntraSample.Events.Api.Validation;

/// <summary>
/// Api layer: validates <see cref="UpdateEventProgramRequest"/> at the HTTP edge, mirroring
/// FR-014 and FR-016. Unlike creation, a start date in the past is permitted — the program may
/// already be underway (FR-015 applies at creation only, per data-model.md). The domain
/// re-enforces the same invariants (defense in depth).
/// </summary>
public sealed class UpdateEventProgramRequestValidator : AbstractValidator<UpdateEventProgramRequest>
{
    /// <summary>Creates the validator with the update-time rulebook.</summary>
    public UpdateEventProgramRequestValidator()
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
            .WithMessage(dateOrderMessage);

        RuleFor(request => request.EndsAt)
            .GreaterThan(request => request.StartsAt)
            .WithMessage(dateOrderMessage);
    }
}
