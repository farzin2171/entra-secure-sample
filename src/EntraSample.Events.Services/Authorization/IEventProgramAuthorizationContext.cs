namespace EntraSample.Events.Services.Authorization;

/// <summary>
/// Services layer: the named authorization seam required by Constitution Article VIII. The
/// service consults this context before every mutation. Phase 1 registers the permissive
/// <see cref="AllowAllAuthorizationContext"/>; Phase 3 swaps in a claims-backed implementation
/// driven by Entra ID scopes — and changes nothing else in the service, controller, or
/// repository. This deliberate seam is what keeps the Phase 3 diff small enough to read in a
/// demo.
/// </summary>
public interface IEventProgramAuthorizationContext
{
    /// <summary>Whether the current caller may create, update, or cancel programs.</summary>
    bool CanEdit { get; }

    /// <summary>Whether the current caller may publish programs.</summary>
    bool CanPublish { get; }

    /// <summary>Whether the current caller may delete programs.</summary>
    bool CanDelete { get; }

    /// <summary>The current caller's identifier, or <see langword="null"/> when unauthenticated (all of Phase 1).</summary>
    string? CurrentUserId { get; }
}
