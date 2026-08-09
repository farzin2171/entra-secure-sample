using EntraSample.Events.Api.Contracts;
using EntraSample.Events.Domain.Enums;
using FluentValidation;

namespace EntraSample.Events.Api.Validation;

/// <summary>
/// Api layer: validates the catalogue query parameters. An unrecognised status value is
/// refused with a 400 that lists the valid values (FR-006, data-model.md query model) rather
/// than surfacing as a bare enum-binding failure.
/// </summary>
public sealed class ListEventProgramsRequestValidator : AbstractValidator<ListEventProgramsRequest>
{
    private static readonly string ValidStatusValues = string.Join(
        ", ", Enum.GetNames<EventProgramStatus>().Select(name => name.ToLowerInvariant()));

    /// <summary>Creates the validator.</summary>
    public ListEventProgramsRequestValidator()
    {
        RuleFor(request => request.Status)
            .Must(status => status is null || Enum.TryParse<EventProgramStatus>(status, ignoreCase: true, out _))
            .WithMessage($"Status must be one of: {ValidStatusValues}.");
    }
}
