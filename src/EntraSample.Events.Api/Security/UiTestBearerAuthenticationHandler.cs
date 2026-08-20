using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace EntraSample.Events.Api.Security;

/// <summary>
/// TEST-ONLY. Wired into <c>Program.cs</c> only when <c>ASPNETCORE_ENVIRONMENT=UiTest</c> —
/// standing in for <c>Microsoft.Identity.Web</c>'s JWT bearer scheme so
/// <c>EntraSample.Events.Web.UiTests</c> can drive the real API process end to end without a
/// live Entra ID tenant (research.md R5 addendum). Trusts whatever <c>roles</c> claims the
/// presented bearer token carries without validating its signature — paired with the Web
/// project's <c>UiTestTokenAcquisition</c>, which is the only thing that ever issues one. Never
/// reachable outside that one named environment.
/// </summary>
public sealed class UiTestBearerAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    /// <summary>The authentication scheme name registered for the UiTest environment.</summary>
    public const string SchemeName = "UiTestBearer";

    private const string BearerPrefix = "Bearer ";

    /// <summary>Creates the handler. Constructor shape required by the ASP.NET Core auth pipeline.</summary>
    public UiTestBearerAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderNames.Authorization, out var header))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var headerValue = header.ToString();
        if (!headerValue.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var token = headerValue[BearerPrefix.Length..];
        JwtSecurityToken jwt;
        try
        {
            jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        }
        catch (ArgumentException exception)
        {
            return Task.FromResult(AuthenticateResult.Fail(exception));
        }

        var identity = new ClaimsIdentity(jwt.Claims, SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
