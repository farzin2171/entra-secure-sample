namespace EntraSample.Events.Domain.Exceptions;

/// <summary>
/// Domain layer: thrown when the current caller is not permitted to perform an operation.
/// Unreachable in Phase 1 (the authorization context allows everything) but wired end to end
/// so Phase 3's Entra ID integration changes no service, controller, or middleware code
/// (Constitution Article VIII). Surfaces as HTTP 403.
/// </summary>
public class ForbiddenException : Exception
{
    /// <summary>Creates the exception with a description of the denied operation.</summary>
    /// <param name="message">Which operation was denied.</param>
    public ForbiddenException(string message)
        : base(message)
    {
    }
}
