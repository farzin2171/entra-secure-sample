namespace EntraSample.Events.Domain.Exceptions;

/// <summary>
/// Domain layer: thrown when a requested resource does not exist. Surfaces as HTTP 404.
/// </summary>
public class NotFoundException : Exception
{
    /// <summary>Creates the exception for the named resource and identifier.</summary>
    /// <param name="resourceName">The kind of resource that was requested.</param>
    /// <param name="id">The identifier that matched nothing.</param>
    public NotFoundException(string resourceName, object id)
        : base($"{resourceName} '{id}' was not found.")
    {
    }
}
