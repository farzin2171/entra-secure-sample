using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace EntraSample.Events.IntegrationTests.Support;

/// <summary>
/// Test-only authentication scheme (research.md R6) standing in for
/// <c>Microsoft.Identity.Web</c>'s JWT bearer scheme. Authenticates only when the request
/// carries an <c>Authorization</c> header — the fake stand-in for "a token was presented" — and
/// adds one <c>roles</c> claim per value supplied via the <see cref="RolesHeader"/> header,
/// letting a test simulate any combination of Entra ID app role grants without a real token. A
/// request with no <c>Authorization</c> header authenticates as nobody, so
/// <c>FallbackPolicy</c> challenges it with a real 401 — the same outcome a missing bearer token
/// produces in production (spec User Story 2). A header value containing
/// <see cref="InvalidTokenMarker"/> fails authentication outright, standing in for an expired or
/// malformed real token — same 401 outcome, different cause.
/// </summary>
public sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    /// <summary>The authentication scheme name registered for the test host.</summary>
    public const string SchemeName = "Test";

    /// <summary>Request header carrying a comma-separated list of <c>roles</c> claim values.</summary>
    public const string RolesHeader = "X-Test-Roles";

    /// <summary>
    /// An <c>Authorization</c> header value containing this marker simulates an expired or
    /// malformed real bearer token — authentication fails rather than finding no token at all.
    /// </summary>
    public const string InvalidTokenMarker = "invalid";

    /// <summary>Creates the handler. Constructor shape required by the ASP.NET Core auth pipeline.</summary>
    public TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderNames.Authorization, out var authorizationHeader)
            || authorizationHeader.All(string.IsNullOrWhiteSpace))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (authorizationHeader.Any(value => value!.Contains(InvalidTokenMarker, StringComparison.OrdinalIgnoreCase)))
        {
            return Task.FromResult(AuthenticateResult.Fail("The token is malformed or expired."));
        }

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "test-caller") };

        if (Request.Headers.TryGetValue(RolesHeader, out var rolesHeader))
        {
            claims.AddRange(rolesHeader
                .SelectMany(value => value?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    ?? [])
                .Select(role => new Claim("roles", role)));
        }

        var identity = new ClaimsIdentity(claims, SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
