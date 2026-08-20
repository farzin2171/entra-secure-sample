using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;

namespace EntraSample.Events.Web.UnitTests.Infrastructure;

/// <summary>
/// Test double for <see cref="ITokenAcquisition"/> (research.md R5, T013) — no test in this
/// suite contacts a real tenant. <see cref="UserAccessToken"/> and <see cref="AppAccessToken"/>
/// are mutable per test: the default encodes all four <c>EventPrograms.*</c> roles, so the
/// unmodified Phase 1/2 tests (which predate sign-in and expect an unrestricted caller) keep
/// passing; a test exercising a narrower grant, or an expired-session/missing-consent
/// re-challenge, replaces the delegate to return fewer roles or throw
/// <see cref="MsalUiRequiredException"/>.
/// </summary>
public sealed class StubTokenAcquisition : ITokenAcquisition
{
    /// <summary>All four permissions — the default caller every Phase 1/2 test predates and expects.</summary>
    public static readonly string[] AllRoles =
        ["EventPrograms.Read", "EventPrograms.Write", "EventPrograms.Publish", "EventPrograms.Cancel"];

    /// <summary>Produces the delegated access token <c>ApiTokenHandler</c>/<c>ClaimsUserPermissions</c> acquire.</summary>
    public Func<IEnumerable<string>, string> UserAccessToken { get; set; } = _ => BuildAccessToken(AllRoles);

    /// <summary>Produces the app-only access token an anonymous visitor's request carries.</summary>
    public Func<string, string> AppAccessToken { get; set; } = _ => BuildAccessToken(["EventPrograms.Read"]);

    /// <summary>Encodes the given <c>roles</c> claims into an unsigned JWT, matching the shape <c>ClaimsUserPermissions</c> reads.</summary>
    /// <param name="roles">The <c>EventPrograms.*</c> role values the token's <c>roles</c> claim should carry.</param>
    public static string BuildAccessToken(IEnumerable<string> roles)
    {
        var claims = roles.Select(role => new Claim("roles", role));
        var token = new JwtSecurityToken(claims: claims);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <inheritdoc />
    public Task<string> GetAccessTokenForUserAsync(
        IEnumerable<string> scopes,
        string? authenticationScheme,
        string? tenantId = null,
        string? userFlow = null,
        ClaimsPrincipal? user = null,
        TokenAcquisitionOptions? tokenAcquisitionOptions = null) =>
        Task.FromResult(UserAccessToken(scopes));

    /// <inheritdoc />
    public Task<AuthenticationResult> GetAuthenticationResultForUserAsync(
        IEnumerable<string> scopes,
        string? authenticationScheme,
        string? tenantId = null,
        string? userFlow = null,
        ClaimsPrincipal? user = null,
        TokenAcquisitionOptions? tokenAcquisitionOptions = null) =>
        throw new NotSupportedException("Not used by this feature's Web-layer code.");

    /// <inheritdoc />
    public Task<string> GetAccessTokenForAppAsync(
        string scope,
        string? authenticationScheme,
        string? tenant = null,
        TokenAcquisitionOptions? tokenAcquisitionOptions = null) =>
        Task.FromResult(AppAccessToken(scope));

    /// <inheritdoc />
    public Task<AuthenticationResult> GetAuthenticationResultForAppAsync(
        string scope,
        string? authenticationScheme,
        string? tenant = null,
        TokenAcquisitionOptions? tokenAcquisitionOptions = null) =>
        throw new NotSupportedException("Not used by this feature's Web-layer code.");

    /// <inheritdoc />
    public void ReplyForbiddenWithWwwAuthenticateHeader(
        IEnumerable<string> scopes,
        MsalUiRequiredException msalServiceException,
        string? authenticationScheme,
        HttpResponse? httpResponse = null) =>
        throw new NotSupportedException("Not used by this feature's Web-layer code.");

    /// <inheritdoc />
    public string GetEffectiveAuthenticationScheme(string? authenticationScheme) =>
        authenticationScheme ?? TestAuthenticationHandler.SchemeName;

    /// <inheritdoc />
    public Task ReplyForbiddenWithWwwAuthenticateHeaderAsync(
        IEnumerable<string> scopes,
        MsalUiRequiredException msalServiceException,
        HttpResponse? httpResponse = null) =>
        throw new NotSupportedException("Not used by this feature's Web-layer code.");
}
