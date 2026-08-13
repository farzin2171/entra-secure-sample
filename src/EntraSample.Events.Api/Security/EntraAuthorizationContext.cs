using EntraSample.Events.Services.Authorization;

namespace EntraSample.Events.Api.Security;

/// <summary>
/// Api layer: the Phase 3 claims-backed implementation of the Phase 1 seam
/// <see cref="IEventProgramAuthorizationContext"/> (Constitution Article VIII). Computes each
/// flag from the current request's <c>roles</c> (app-only, this phase) and <c>scp</c>
/// (delegated, Phase 3b, inert this phase) claims — see data-model.md and research.md R3 for why
/// <see cref="CanEdit"/> is an OR of two permissions rather than the interface gaining a fourth
/// flag.
/// </summary>
public sealed class EntraAuthorizationContext : IEventProgramAuthorizationContext
{
    private const string RolesClaimType = "roles";
    private const string ScopeClaimType = "http://schemas.microsoft.com/identity/claims/scope";

    private readonly IHttpContextAccessor _httpContextAccessor;

    /// <summary>Creates the context.</summary>
    /// <param name="httpContextAccessor">Resolves the current request's authenticated user.</param>
    public EntraAuthorizationContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    /// <inheritdoc />
    public bool CanEdit => HasPermission("EventPrograms.Write") || HasPermission("EventPrograms.Cancel");

    /// <inheritdoc />
    public bool CanPublish => HasPermission("EventPrograms.Publish");

    /// <inheritdoc />
    public bool CanDelete => HasPermission("EventPrograms.Write");

    /// <inheritdoc />
    public string? CurrentUserId =>
        GetClaim("oid") ?? GetClaim("azp") ?? GetClaim("appid");

    private bool HasPermission(string permission)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user is null)
        {
            return false;
        }

        var x = user.FindAll(ScopeClaimType)
                .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToList();
        return user.FindAll(RolesClaimType).Any(claim => claim.Value == permission)
            || user.FindAll(ScopeClaimType)
                .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Contains(permission);
    }

    private string? GetClaim(string claimType) => _httpContextAccessor.HttpContext?.User.FindFirst(claimType)?.Value;
}
