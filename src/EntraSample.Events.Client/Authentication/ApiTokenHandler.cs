using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Identity.Web;

namespace EntraSample.Events.Client.Authentication;

/// <summary>
/// Client layer: the token-acquisition attachment point (Constitution Article VIII). Acquires a
/// delegated access token for the signed-in user via <c>ITokenAcquisition.GetAccessTokenForUserAsync</c>
/// when a user is signed in, or an app-only (client-credentials) token via
/// <c>ITokenAcquisition.GetAccessTokenForAppAsync</c> otherwise — the latter is what lets an
/// anonymous visitor still read the catalogue from an API that requires a token on every request
/// (research.md addendum; requires the Web app's own service principal to hold the
/// <c>EventPrograms.Read</c> app role). This is delegated token acquisition, not an on-behalf-of
/// exchange: the Web app performed its own interactive sign-in and already holds the user's
/// session, so there is no bearer token being exchanged for another (research.md R2).
/// </summary>
public sealed class ApiTokenHandler : DelegatingHandler
{

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IReadOnlyList<string> _delegatedScopes;
    private readonly string _appOnlyScope;

    /// <summary>Creates the handler.</summary>
    /// <param name="httpContextAccessor">
    /// Resolves the current request's user and request-scoped services. Scoped services
    /// (<see cref="ITokenAcquisition"/>) are resolved from <see cref="HttpContext.RequestServices"/>
    /// at send time rather than constructor-injected, because <c>IHttpClientFactory</c> can create
    /// message handlers outside the current request's DI scope.
    /// </param>
    /// <param name="delegatedScopes">The delegated scopes requested for a signed-in user.</param>
    /// <param name="appOnlyScope">The client-credentials scope requested for an anonymous visitor.</param>
    public ApiTokenHandler(
        IHttpContextAccessor httpContextAccessor,
        IReadOnlyList<string> delegatedScopes,
        string appOnlyScope)
    {
        _httpContextAccessor = httpContextAccessor;
        _delegatedScopes = delegatedScopes;
        _appOnlyScope = appOnlyScope;
    }

    /// <summary>Attaches a bearer token, then re-raises an authenticated 401 as a re-challenge signal.</summary>
    /// <param name="request">The outgoing API request.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var httpContext = _httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException(
                "ApiTokenHandler requires an active HttpContext to acquire a token.");
        var tokenAcquisition = httpContext.RequestServices.GetRequiredService<ITokenAcquisition>();
        var isSignedIn = httpContext.User.Identity?.IsAuthenticated ?? false;

        var accessToken = isSignedIn
            ? await tokenAcquisition.GetAccessTokenForUserAsync(_delegatedScopes)
            : await tokenAcquisition.GetAccessTokenForAppAsync(_appOnlyScope);

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var response = await base.SendAsync(request, cancellationToken);

        if (isSignedIn && response.StatusCode == HttpStatusCode.Unauthorized)
        {
            // The token acquisition believed it had a good token, but the API disagreed
            // (revocation, clock skew, or similar) — FR-016 requires a re-challenge here, not a
            // ServiceUnavailable page. AuthorizeForScopesAttribute on the controller catches this
            // exact exception type and issues the challenge; EventProgramApiClient is careful not
            // to swallow it into ApiResult.Unavailable (see its SendAsync/SendForPayloadAsync).
            throw new Microsoft.Identity.Client.MsalUiRequiredException(
                "invalid_grant",
                "The Event Programs API rejected the request as unauthenticated.");
        }

        return response;
    }
}
