namespace EntraSample.Events.Domain.Exceptions;

/// <summary>
/// Domain layer: thrown when an operation is forbidden by the entity's current lifecycle state
/// (FR-012) — for example publishing an already-published program. Distinct from a validation
/// failure. Surfaces as HTTP 409.
/// </summary>
public class ConflictException : Exception
{
    /// <summary>Creates the exception with a description of the state conflict.</summary>
    /// <param name="message">Why the current state forbids the operation.</param>
    public ConflictException(string message)
        : base(message)
    {
    }
}
