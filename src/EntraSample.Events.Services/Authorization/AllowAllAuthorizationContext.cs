namespace EntraSample.Events.Services.Authorization;

/// <summary>
/// Services layer: the Phase 1 default for <see cref="IEventProgramAuthorizationContext"/> —
/// permits everything and reports no user, because Phases 1 and 2 ship unauthenticated by
/// design (Constitution Article VIII). Phase 3 replaces this registration with a claims-backed
/// implementation.
/// </summary>
public sealed class AllowAllAuthorizationContext : IEventProgramAuthorizationContext
{
    /// <inheritdoc />
    public bool CanEdit => true;

    /// <inheritdoc />
    public bool CanPublish => true;

    /// <inheritdoc />
    public bool CanDelete => true;

    /// <inheritdoc />
    public string? CurrentUserId => null;
}
