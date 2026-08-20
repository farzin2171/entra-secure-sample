using System.Net;
using EntraSample.Events.Web.UnitTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Identity.Client;

namespace EntraSample.Events.Web.UnitTests.Controllers;

/// <summary>
/// The "My tokens" demo page: anonymous visitors are challenged like any other protected page; a
/// signed-in visitor sees their ID token claims and the API access token's claims (including
/// <c>roles</c>); a token-acquisition failure becomes a page message, not an error page, except
/// for <see cref="MsalUiRequiredException"/>, which re-challenges like everywhere else.
/// </summary>
public class TokensControllerTests : IClassFixture<WebAppFixture>
{
    private readonly WebAppFixture _fixture;

    public TokensControllerTests(WebAppFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Index_Anonymous_Challenges()
    {
        using var client = _fixture.CreateAnonymousClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/tokens");

        response.StatusCode.Should().Be(HttpStatusCode.Found, "a challenge, never an error page");
        response.Headers.Location!.OriginalString.Should().StartWith(TestAuthenticationHandler.ChallengePath);
    }

    [Fact]
    public async Task Index_SignedIn_ShowsIdTokenClaimsAndAccessTokenClaims()
    {
        using var client = _fixture.CreateSignedInClient(
            givenName: "Ada",
            familyName: "Lovelace",
            preferredUsername: "ada.lovelace@example.com");

        var html = await client.GetStringAsync("/tokens");

        html.Should().Contain("given_name").And.Contain("Ada");
        html.Should().Contain("preferred_username").And.Contain("ada.lovelace@example.com");
        html.Should().Contain("EventPrograms.Read", "the default stub grants every role");
        html.Should().Contain("not available in this session", "the test scheme never captures a raw ID token");
    }

    [Fact]
    public async Task Index_SignedIn_IsNeverCached()
    {
        using var client = _fixture.CreateClient();

        var response = await client.GetAsync("/tokens");

        response.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact]
    public async Task Index_AccessTokenAcquisitionFails_ShowsAMessageNotAnErrorPage()
    {
        _fixture.TokenAcquisition.UserAccessToken = _ => throw new InvalidOperationException("transient failure");
        try
        {
            using var client = _fixture.CreateClient();

            var response = await client.GetAsync("/tokens");
            var html = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            html.Should().Contain("could not be acquired right now");
        }
        finally
        {
            _fixture.TokenAcquisition.UserAccessToken = _ => StubTokenAcquisition.BuildAccessToken(StubTokenAcquisition.AllRoles);
        }
    }

    [Fact]
    public async Task Index_MissingConsent_ReChallenges()
    {
        _fixture.TokenAcquisition.UserAccessToken = _ =>
            throw new MsalUiRequiredException("invalid_grant", "Consent is required for one or more scopes.");
        try
        {
            using var client = _fixture.CreateClient(
                new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

            var response = await client.GetAsync("/tokens");

            response.StatusCode.Should().Be(HttpStatusCode.Found, "a re-challenge for consent, never a server error");
            response.Headers.Location!.OriginalString.Should().StartWith(TestAuthenticationHandler.ChallengePath);
        }
        finally
        {
            _fixture.TokenAcquisition.UserAccessToken = _ => StubTokenAcquisition.BuildAccessToken(StubTokenAcquisition.AllRoles);
        }
    }
}
