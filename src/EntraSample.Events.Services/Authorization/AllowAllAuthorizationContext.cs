namespace EntraSample.Events.Services.Authorization;

/// <summary>
/// Services layer: the Phase 1 default for <see cref="IEventProgramAuthorizationContext"/> —
/// permits everything and reports no user, because Phases 1 and 2 ship unauthenticated by
/// design (Constitution Article VIII). Phase 3 overrides this registration with a claims-backed
/// implementation (<c>EntraAuthorizationContext</c> in the Api project's composition root —
/// research.md R2) but keeps this type registered in
/// <see cref="EntraSample.Events.Services.Modules.ServiceModule"/>: the integration test suite
/// still resolves it for any test that doesn't need permission differentiation.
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
