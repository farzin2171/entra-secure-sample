using System.IdentityModel.Tokens.Jwt;
using EntraSample.Events.Web.Authentication;
using EntraSample.Events.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;

namespace EntraSample.Events.Web.Controllers;

/// <summary>
/// Web layer: a signed-in-only demo page showing the raw claims and tokens Entra ID issued for
/// the current session — the in-app equivalent of pasting a token into jwt.ms (quickstart.md
/// already points readers there). Teaching aid only; a production app has no business rendering
/// bearer tokens into HTML. <see cref="AuthorizeForScopesAttribute"/> mirrors
/// <see cref="EventProgramsController"/>'s re-challenge behavior on missing consent or session
/// expiry (FR-009, research.md R3).
/// </summary>
[Authorize]
[AuthorizeForScopes(ScopeKeySection = "EventProgramsApi:ScopesForConsent")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class TokensController : Controller
{
    private readonly ITokenAcquisition _tokenAcquisition;
    private readonly string[] _scopes;

    /// <summary>Creates the controller.</summary>
    /// <param name="tokenAcquisition">Acquires the same delegated token <c>ApiTokenHandler</c> attaches.</param>
    /// <param name="apiOptions">The delegated scopes to request when acquiring that token.</param>
    public TokensController(ITokenAcquisition tokenAcquisition, IOptions<EventProgramsApiOptions> apiOptions)
    {
        _tokenAcquisition = tokenAcquisition;
        _scopes = apiOptions.Value.Scopes;
    }

    /// <summary>Shows the signed-in session's ID token claims and the API access token, raw and decoded.</summary>
    [HttpGet("/tokens")]
    public async Task<IActionResult> Index()
    {
        var idToken = await HttpContext.GetTokenAsync("id_token");

        string? accessToken = null;
        string? accessTokenError = null;
        try
        {
            accessToken = await _tokenAcquisition.GetAccessTokenForUserAsync(_scopes);
        }
        catch (Exception exception) when (exception is not MsalUiRequiredException)
        {
            // A genuine MsalUiRequiredException is left to propagate: AuthorizeForScopes turns
            // it into the same re-challenge every other action gets. Anything else (a transient
            // MSAL/network failure) becomes a message on this page instead of an error page.
            accessTokenError = "The access token could not be acquired right now: " + exception.Message;
        }

        var model = new TokenInfoViewModel
        {
            IdToken = idToken,
            IdTokenClaims = User.Claims.ToList(),
            AccessToken = accessToken,
            AccessTokenClaims = accessToken is null
                ? []
                : new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims.ToList(),
            AccessTokenError = accessTokenError,
        };

        return View(model);
    }
}
