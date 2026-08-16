using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EntraSample.Events.Contracts;
using EntraSample.Events.Web.UnitTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Identity.Client;

namespace EntraSample.Events.Web.UnitTests.Controllers;

/// <summary>
/// Phase 3b acceptance scenarios (spec.md User Stories 1-3), driven through the full web stack
/// against the scripted API and <see cref="TestAuthenticationHandler"/> (research.md R5) — no
/// test here ever contacts a real tenant.
/// </summary>
public class AuthenticationFlowTests : IClassFixture<WebAppFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly WebApplicationFactoryClientOptions NoAutoRedirect =
        new() { AllowAutoRedirect = false };

    private readonly WebAppFixture _fixture;

    public AuthenticationFlowTests(WebAppFixture fixture)
    {
        _fixture = fixture;
    }

    private static EventProgramResponse Program(Guid id, EventProgramStatusDto status) =>
        new(
            id,
            "Autumn Tech Days",
            "Two days of talks.",
            "Montreal",
            250,
            new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 10, 2, 17, 0, 0, TimeSpan.Zero),
            status,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch);

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, object body) =>
        new(statusCode)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(body, body.GetType(), Json), Encoding.UTF8, "application/json"),
        };

    private static HttpResponseMessage ApiPage(IReadOnlyList<EventProgramResponse> items) =>
        JsonResponse(HttpStatusCode.OK, new PagedResponse<EventProgramResponse>(items, 1, 20, items.Count, 1));

    private static string ExtractAntiForgeryToken(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        match.Success.Should().BeTrue("the page must carry an anti-forgery token (FR-117)");
        return match.Groups[1].Value;
    }

    private static FormUrlEncodedContent FormWithToken(string token, Dictionary<string, string>? fields = null)
    {
        var form = fields is null ? new Dictionary<string, string>() : new Dictionary<string, string>(fields);
        form["__RequestVerificationToken"] = token;
        return new FormUrlEncodedContent(form);
    }

    // ---------------------------------------------------------------------------------------
    // User Story 1 — browse anonymously, sign in to contribute
    // ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Index_Anonymous_RendersReadOnlyWithSignInAndNoWriteControls()
    {
        // Acceptance Scenario 1.
        _fixture.Script = _ => ApiPage([Program(Guid.NewGuid(), EventProgramStatusDto.Published)]);
        using var client = _fixture.CreateAnonymousClient();

        var response = await client.GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        html.Should().Contain("Sign in");
        html.Should().NotContain("New program", "an anonymous visitor sees no write controls");
    }

    [Fact]
    public async Task Create_Anonymous_ChallengesInsteadOfErroring_AndTheReturnUrlIsTheOriginalPage()
    {
        // Acceptance Scenarios 2 and 3: a challenge, not an error, and it names the originally
        // requested page as where sign-in should return to.
        using var client = _fixture.CreateAnonymousClient(NoAutoRedirect);

        var response = await client.GetAsync("/event-programs/create");

        response.StatusCode.Should().Be(HttpStatusCode.Found, "a challenge, never a 500 or an error page");
        response.Headers.Location!.OriginalString.Should().StartWith(TestAuthenticationHandler.ChallengePath);
        response.Headers.Location!.OriginalString.Should().Contain(
            Uri.EscapeDataString("/event-programs/create"),
            "sign-in must return to the page the visitor originally asked for, not the home page");
    }

    [Fact]
    public async Task Publish_SignedIn_Succeeds_AndTheApiCallCarriesABearerToken()
    {
        // Acceptance Scenario 4, FR-008: every outbound call to the API carries the acquired
        // access token as a bearer token.
        var id = Guid.NewGuid();
        _fixture.Script = request => request.RequestUri!.AbsolutePath.EndsWith($"/{id}/publish", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.NoContent)
            : JsonResponse(HttpStatusCode.OK, Program(id, EventProgramStatusDto.Draft));
        using var client = _fixture.CreateClient();

        var detailsHtml = await client.GetStringAsync($"/event-programs/{id}");
        var token = ExtractAntiForgeryToken(detailsHtml);
        var response = await client.PostAsync($"/event-programs/{id}/publish", FormWithToken(token));

        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be($"/event-programs/{id}");
        (await response.Content.ReadAsStringAsync()).Should().Contain("The program is now published.");

        var publishRequest = _fixture.ApiRequests.Should().ContainSingle(
            request => request.RequestUri!.AbsolutePath.EndsWith($"/{id}/publish", StringComparison.Ordinal))
            .Subject;
        publishRequest.Headers.Authorization.Should().NotBeNull();
        publishRequest.Headers.Authorization!.Scheme.Should().Be("Bearer");
        publishRequest.Headers.Authorization!.Parameter.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ProtectedPage_SignedIn_IsNeverCached()
    {
        // Acceptance Scenario 5 (the mechanism, not the OIDC round trip itself — research.md R5:
        // ending the real Entra ID session is manual-only): pressing Back after sign-out must not
        // resurface a previously rendered authenticated page, which no-store cache headers ensure.
        using var client = _fixture.CreateClient();

        var response = await client.GetAsync("/event-programs/create");

        response.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    // ---------------------------------------------------------------------------------------
    // User Story 2 — see who is signed in
    // ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Header_SignedInWithGivenAndFamilyName_ShowsExactlyTwoUppercaseInitials()
    {
        // Acceptance Scenario 1.
        _fixture.Script = _ => ApiPage([]);
        using var client = _fixture.CreateSignedInClient(givenName: "ada", familyName: "lovelace");

        var html = await client.GetStringAsync("/");

        html.Should().Contain(">AL<");
    }

    [Fact]
    public async Task Header_SignedInWithOnlyASingleWordDisplayName_ShowsOneNonEmptyInitial()
    {
        // Acceptance Scenario 2 + edge case: a single-word name yields exactly one initial.
        _fixture.Script = _ => ApiPage([]);
        using var client = _fixture.CreateSignedInClient(displayName: "Grace");

        var html = await client.GetStringAsync("/");

        html.Should().Contain(">G<");
    }

    [Fact]
    public async Task Header_SignedIn_HoverMenuShowsDisplayNameAccountNameAndSignOut()
    {
        // Acceptance Scenario 3.
        _fixture.Script = _ => ApiPage([]);
        using var client = _fixture.CreateSignedInClient(
            givenName: "Ada",
            familyName: "Lovelace",
            displayName: "Ada Lovelace",
            preferredUsername: "ada.lovelace@example.com");

        var html = await client.GetStringAsync("/");

        html.Should().Contain("Ada Lovelace");
        html.Should().Contain("ada.lovelace@example.com");
        html.Should().Contain("Sign out");
    }

    [Fact]
    public async Task Header_SignedOut_ShowsSignInInTheSamePosition()
    {
        // Acceptance Scenario 4.
        _fixture.Script = _ => ApiPage([]);
        using var client = _fixture.CreateAnonymousClient();

        var html = await client.GetStringAsync("/");

        html.Should().Contain("Sign in");
        html.Should().NotContain("Sign out");
    }

    // ---------------------------------------------------------------------------------------
    // User Story 3 — clear boundaries when permission or session is missing
    // ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Publish_ReadOnlyUser_IsRefusedInPlaceWithNoDataLoss()
    {
        // Acceptance Scenario 1, FR-317: refused with an in-app message on the same page. The
        // anti-forgery token comes from the Create page — the read-only Details page renders no
        // Publish form (and so no token) once CanPublish is false, which is exactly the courtesy
        // hiding FR-318 describes; a token from anywhere in the same session is valid.
        var id = Guid.NewGuid();
        _fixture.Script = request => request.RequestUri!.AbsolutePath.EndsWith($"/{id}/publish", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.Forbidden)
            : JsonResponse(HttpStatusCode.OK, Program(id, EventProgramStatusDto.Draft));
        using var client = _fixture.CreateClient();

        _fixture.TokenAcquisition.UserAccessToken = _ => StubTokenAcquisition.BuildAccessToken(["EventPrograms.Read"]);
        try
        {
            var token = ExtractAntiForgeryToken(await client.GetStringAsync("/event-programs/create"));

            var response = await client.PostAsync($"/event-programs/{id}/publish", FormWithToken(token));
            var html = await response.Content.ReadAsStringAsync();

            response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be(
                $"/event-programs/{id}", "the refusal lands back on the same page, not an error page");
            html.Should().Contain(
                "does not have permission to publish",
                "an in-app message explains the refusal (FR-317)");
        }
        finally
        {
            _fixture.TokenAcquisition.UserAccessToken = _ => StubTokenAcquisition.BuildAccessToken(StubTokenAcquisition.AllRoles);
        }
    }

    [Fact]
    public async Task Create_ExpiredSession_ReChallengesRatherThanFailingInsideTheApiCall()
    {
        // Acceptance Scenario 2: the session cookie itself is still valid (this request
        // authenticates), but the cached refresh token MSAL would use to renew the API access
        // token is not — the realistic shape of an expired session (research.md addendum).
        _fixture.TokenAcquisition.UserAccessToken = _ =>
            throw new MsalUiRequiredException("invalid_grant", "The refresh token has expired.");
        try
        {
            using var client = _fixture.CreateClient(NoAutoRedirect);
            var token = ExtractAntiForgeryToken(await client.GetStringAsync("/event-programs/create"));

            var response = await client.PostAsync(
                "/event-programs/create",
                FormWithToken(token, new Dictionary<string, string>
                {
                    ["Title"] = "Autumn Tech Days",
                    ["Location"] = "Montreal",
                    ["Capacity"] = "250",
                    ["StartsAt"] = "2026-10-01T09:00",
                    ["EndsAt"] = "2026-10-02T17:00",
                }));

            response.StatusCode.Should().Be(HttpStatusCode.Found, "a re-challenge, never a 500");
            response.Headers.Location!.OriginalString.Should().StartWith(TestAuthenticationHandler.ChallengePath);
        }
        finally
        {
            _fixture.TokenAcquisition.UserAccessToken = _ => StubTokenAcquisition.BuildAccessToken(StubTokenAcquisition.AllRoles);
        }
    }

    [Fact]
    public async Task Create_MissingConsent_ReChallengesRatherThanProducingA500()
    {
        // Acceptance Scenario 3: MSAL raises the same exception shape for missing/incremental
        // consent as for an expired refresh token (research.md addendum) — AuthorizeForScopes
        // handles both through the one path.
        _fixture.TokenAcquisition.UserAccessToken = _ =>
            throw new MsalUiRequiredException("invalid_grant", "Consent is required for one or more scopes.");
        try
        {
            using var client = _fixture.CreateClient(NoAutoRedirect);
            var token = ExtractAntiForgeryToken(await client.GetStringAsync("/event-programs/create"));

            var response = await client.PostAsync(
                "/event-programs/create",
                FormWithToken(token, new Dictionary<string, string>
                {
                    ["Title"] = "Autumn Tech Days",
                    ["Location"] = "Montreal",
                    ["Capacity"] = "250",
                    ["StartsAt"] = "2026-10-01T09:00",
                    ["EndsAt"] = "2026-10-02T17:00",
                }));

            response.StatusCode.Should().Be(HttpStatusCode.Found, "a re-challenge for consent, never a server error");
            response.Headers.Location!.OriginalString.Should().StartWith(TestAuthenticationHandler.ChallengePath);
        }
        finally
        {
            _fixture.TokenAcquisition.UserAccessToken = _ => StubTokenAcquisition.BuildAccessToken(StubTokenAcquisition.AllRoles);
        }
    }

    [Fact]
    public async Task Publish_ApiRejectsAsUnauthenticated_ReChallenges()
    {
        // Acceptance Scenario 4, FR-016: the API itself answers 401 even though token
        // acquisition believed it had a good token.
        var id = Guid.NewGuid();
        _fixture.Script = request => request.RequestUri!.AbsolutePath.EndsWith($"/{id}/publish", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
            : JsonResponse(HttpStatusCode.OK, Program(id, EventProgramStatusDto.Draft));
        using var client = _fixture.CreateClient(NoAutoRedirect);

        var detailsHtml = await client.GetStringAsync($"/event-programs/{id}");
        var token = ExtractAntiForgeryToken(detailsHtml);
        var response = await client.PostAsync($"/event-programs/{id}/publish", FormWithToken(token));

        response.StatusCode.Should().Be(HttpStatusCode.Found, "a re-challenge, never a 500");
        response.Headers.Location!.OriginalString.Should().StartWith(TestAuthenticationHandler.ChallengePath);
    }
}
