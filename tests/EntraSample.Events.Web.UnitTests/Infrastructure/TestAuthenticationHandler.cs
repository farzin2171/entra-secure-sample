using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EntraSample.Events.Web.UnitTests.Infrastructure;

/// <summary>
/// Test-only authentication scheme (research.md R5) standing in for
/// <c>Microsoft.Identity.Web</c>'s OpenID Connect scheme, so no test in this suite ever contacts
/// a real tenant. A request carrying <see cref="SignedInHeader"/> authenticates with whatever ID
/// claims the other <c>X-Test-*</c> headers supply; a request without it authenticates as
/// nobody, so <c>[Authorize]</c> challenges it exactly as a missing session would in production.
/// <see cref="HandleChallengeAsync"/> stands in for the redirect to Entra ID: a 302 whose
/// <c>Location</c> carries the original request's return URL (FR-005), distinguishable from an
/// error response, without a real identity provider to redirect to.
/// </summary>
public sealed class TestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    /// <summary>The authentication scheme name registered for the test host.</summary>
    public const string SchemeName = "Test";

    /// <summary>Presence of this header signals a signed-in request.</summary>
    public const string SignedInHeader = "X-Test-SignedIn";

    /// <summary>Carries the <c>given_name</c> claim, if any.</summary>
    public const string GivenNameHeader = "X-Test-GivenName";

    /// <summary>Carries the <c>family_name</c> claim, if any.</summary>
    public const string FamilyNameHeader = "X-Test-FamilyName";

    /// <summary>Carries the <c>name</c> (display name) claim, if any.</summary>
    public const string DisplayNameHeader = "X-Test-DisplayName";

    /// <summary>Carries the <c>preferred_username</c> claim, if any.</summary>
    public const string PreferredUsernameHeader = "X-Test-PreferredUsername";

    /// <summary>The path <see cref="HandleChallengeAsync"/> redirects to, standing in for Entra ID.</summary>
    public const string ChallengePath = "/test-signin";

    /// <summary>Creates the handler. Constructor shape required by the ASP.NET Core auth pipeline.</summary>
    public TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.ContainsKey(SignedInHeader))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim>();
        AddClaimIfPresent(claims, GivenNameHeader, "given_name");
        AddClaimIfPresent(claims, FamilyNameHeader, "family_name");
        AddClaimIfPresent(claims, DisplayNameHeader, "name");
        AddClaimIfPresent(claims, PreferredUsernameHeader, "preferred_username");

        var identity = new ClaimsIdentity(claims, SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    /// <inheritdoc />
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        // [Authorize]'s automatic challenge calls ChallengeAsync() with no explicit properties,
        // so RedirectUri is null here. Real Cookie/OpenIdConnect handlers default it to the
        // current request in this same situation (FR-005) — replicated here so the test proves
        // that guarantee rather than assuming it.
        var returnUrl = string.IsNullOrEmpty(properties.RedirectUri)
            ? Request.PathBase + Request.Path + Request.QueryString
            : properties.RedirectUri;

        Response.StatusCode = StatusCodes.Status302Found;
        Response.Headers.Location = $"{ChallengePath}?ReturnUrl={Uri.EscapeDataString(returnUrl)}";
        return Task.CompletedTask;
    }

    private void AddClaimIfPresent(List<Claim> claims, string header, string claimType)
    {
        if (Request.Headers.TryGetValue(header, out var value) && !string.IsNullOrWhiteSpace(value))
        {
            claims.Add(new Claim(claimType, value!));
        }
    }
}
