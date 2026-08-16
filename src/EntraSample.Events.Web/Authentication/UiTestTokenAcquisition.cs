using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;

namespace EntraSample.Events.Web.Authentication;

/// <summary>
/// TEST-ONLY. Paired with <see cref="UiTestAuthenticationHandler"/> — wired into
/// <c>Program.cs</c> only when <c>ASPNETCORE_ENVIRONMENT=UiTest</c>. Produces one fixed, unsigned,
/// fully-permissioned access token that the API's matching <c>UiTestBearerAuthenticationHandler</c>
/// decodes as-is (no signature check), so <c>ApiTokenHandler</c> and <c>ClaimsUserPermissions</c>
/// need no test-specific branching of their own — from their point of view this is just
/// <see cref="ITokenAcquisition"/>, the same as in every other environment.
/// </summary>
public sealed class UiTestTokenAcquisition : ITokenAcquisition
{
    private static readonly string[] AllRoles =
        ["EventPrograms.Read", "EventPrograms.Write", "EventPrograms.Publish", "EventPrograms.Cancel"];

    private static readonly Lazy<string> Token = new(() =>
    {
        var claims = AllRoles.Select(role => new Claim("roles", role));
        var jwt = new JwtSecurityToken(claims: claims);
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    });

    /// <inheritdoc />
    public Task<string> GetAccessTokenForUserAsync(
        IEnumerable<string> scopes,
        string? authenticationScheme,
        string? tenantId = null,
        string? userFlow = null,
        ClaimsPrincipal? user = null,
        TokenAcquisitionOptions? tokenAcquisitionOptions = null) =>
        Task.FromResult(Token.Value);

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
        Task.FromResult(Token.Value);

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
        authenticationScheme ?? UiTestAuthenticationHandler.SchemeName;

    /// <inheritdoc />
    public Task ReplyForbiddenWithWwwAuthenticateHeaderAsync(
        IEnumerable<string> scopes,
        MsalUiRequiredException msalServiceException,
        HttpResponse? httpResponse = null) =>
        throw new NotSupportedException("Not used by this feature's Web-layer code.");
}
