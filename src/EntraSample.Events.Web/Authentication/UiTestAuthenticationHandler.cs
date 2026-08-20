using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EntraSample.Events.Web.Authentication;

/// <summary>
/// TEST-ONLY. Wired into <c>Program.cs</c> only when <c>ASPNETCORE_ENVIRONMENT=UiTest</c>: every
/// request authenticates as one fixed identity, so <c>EntraSample.Events.Web.UiTests</c>'s
/// Playwright suite can drive the real create/edit/publish/cancel/delete flows against the real
/// process without an interactive Entra ID sign-in (research.md R5 addendum — that suite's job is
/// proving real HTTP wiring end to end, not the sign-in UI itself, which the in-process
/// <c>WebApplicationFactory</c> suite already covers with its own <c>TestAuthenticationHandler</c>).
/// Never reachable outside that one named environment.
/// </summary>
public sealed class UiTestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    /// <summary>The authentication scheme name registered for the UiTest environment.</summary>
    public const string SchemeName = "UiTest";

    /// <summary>Creates the handler. Constructor shape required by the ASP.NET Core auth pipeline.</summary>
    public UiTestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        Claim[] claims =
        [
            new Claim("given_name", "UI"),
            new Claim("family_name", "Test"),
            new Claim("name", "UI Test"),
            new Claim("preferred_username", "ui.test@example.com"),
        ];
        var identity = new ClaimsIdentity(claims, SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
