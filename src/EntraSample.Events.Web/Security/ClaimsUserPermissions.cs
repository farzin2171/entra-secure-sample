using System.IdentityModel.Tokens.Jwt;
using EntraSample.Events.Web.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;

namespace EntraSample.Events.Web.Security;

/// <summary>
/// Web layer: the claims-backed <see cref="IUserPermissions"/> (Constitution Article VIII),
/// replacing <see cref="AllowAllUserPermissions"/> in <c>WebModule</c>. Reads the <c>roles</c>
/// claim from the delegated API access token — not the ID token, and not <c>scp</c> — mirroring
/// the Services-layer mapping Phase 3a established for <c>IEventProgramAuthorizationContext</c>
/// (data-model.md, research.md R1). This mapping is a courtesy only: every action it gates is
/// independently re-checked by the API's own permission check (FR-318).
/// </summary>
public sealed class ClaimsUserPermissions : IUserPermissions
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ITokenAcquisition _tokenAcquisition;
    private readonly string[] _scopes;

    // Evaluated at most once per request, and only when a CanX flag is actually consulted —
    // anonymous requests never reach ResolveRoles (the HasRole guard below short-circuits
    // first), so GetAccessTokenForUserAsync is never called without a signed-in user.
    private readonly Lazy<HashSet<string>> _roles;

    /// <summary>Creates the permissions seam.</summary>
    /// <param name="httpContextAccessor">Resolves the current request's signed-in user.</param>
    /// <param name="tokenAcquisition">Acquires the same delegated token <c>ApiTokenHandler</c> attaches.</param>
    /// <param name="apiOptions">The delegated scopes to request when acquiring that token.</param>
    public ClaimsUserPermissions(
        IHttpContextAccessor httpContextAccessor,
        ITokenAcquisition tokenAcquisition,
        IOptions<EventProgramsApiOptions> apiOptions)
    {
        _httpContextAccessor = httpContextAccessor;
        _tokenAcquisition = tokenAcquisition;
        _scopes = apiOptions.Value.Scopes;
        _roles = new Lazy<HashSet<string>>(ResolveRoles);
    }

    /// <inheritdoc />
    public bool CanEdit => HasRole("EventPrograms.Write") || HasRole("EventPrograms.Cancel");

    /// <inheritdoc />
    public bool CanPublish => HasRole("EventPrograms.Publish");

    /// <inheritdoc />
    public bool CanDelete => HasRole("EventPrograms.Write");

    /// <inheritdoc />
    public string DisplayName => IsSignedIn ? _httpContextAccessor.HttpContext!.User.DisplayName() : "Guest";

    private bool IsSignedIn => _httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;

    private bool HasRole(string role) => IsSignedIn && _roles.Value.Contains(role);

    private HashSet<string> ResolveRoles()
    {
        // Blocking is safe here: by the time a CanX flag is consulted (EventProgramDetailsViewModel,
        // built after the controller's own API call for the same request), ApiTokenHandler has
        // already acquired and cached this exact token for these exact scopes, so this resolves
        // from the in-memory token cache rather than a live network round trip.
        var accessToken = _tokenAcquisition.GetAccessTokenForUserAsync(_scopes).GetAwaiter().GetResult();
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);

        return jwt.Claims.Where(claim => claim.Type == "roles").Select(claim => claim.Value).ToHashSet();
    }
}
