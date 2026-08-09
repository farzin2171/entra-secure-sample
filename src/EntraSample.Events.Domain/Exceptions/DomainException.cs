namespace EntraSample.Events.Domain.Exceptions;

/// <summary>
/// Domain layer: thrown when input violates a domain invariant. Carries the offending fields
/// and their messages so the API layer can report every failure in the single consistent error
/// shape required by FR-017. Surfaces as HTTP 400.
/// </summary>
public class DomainException : Exception
{
    /// <summary>Creates the exception with the fields that failed validation.</summary>
    /// <param name="message">A human-readable summary of the failure.</param>
    /// <param name="errors">Each offending field mapped to its validation messages.</param>
    public DomainException(string message, IReadOnlyDictionary<string, string[]> errors)
        : base(message)
    {
        Errors = errors;
    }

    /// <summary>The offending fields, each mapped to its validation messages.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
