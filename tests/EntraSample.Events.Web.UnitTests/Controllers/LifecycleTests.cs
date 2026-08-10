using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EntraSample.Events.Contracts;
using EntraSample.Events.Web.UnitTests.Infrastructure;
using FluentAssertions;

namespace EntraSample.Events.Web.UnitTests.Controllers;

/// <summary>
/// US5 (acceptance scenarios US5-1..US5-4) driven through the full web stack against the
/// scripted API: publish flips the badge with a confirmation (FR-109, FR-114), cancel and
/// delete only act through their dedicated confirmation pages' POSTs (FR-110, FR-121), a
/// refused transition lands on the details page as plain language (FR-113), and every
/// state-changing POST is anti-forgery-gated (FR-117).
/// </summary>
public class LifecycleTests : IClassFixture<WebAppFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly WebAppFixture _fixture;

    public LifecycleTests(WebAppFixture fixture)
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

    private static HttpResponseMessage ConflictResponse(string detail) =>
        JsonResponse(HttpStatusCode.Conflict, new { title = "Conflict", detail });

    /// <summary>
    /// Scripts a one-program API whose state the lifecycle POST can flip: GETs serve
    /// <paramref name="current"/>'s latest value; the transition request gets the scripted
    /// answer. The web app has no state of its own — the badge can only change because the
    /// next GET re-reads the API (FR-106).
    /// </summary>
    private void ScriptApi(
        Func<EventProgramResponse> current,
        Func<HttpRequestMessage, HttpResponseMessage?> onTransition)
    {
        _fixture.Script = request =>
            onTransition(request)
            ?? (request.RequestUri!.AbsolutePath.EndsWith($"/{current().Id}", StringComparison.Ordinal)
                ? JsonResponse(HttpStatusCode.OK, current())
                : JsonResponse(
                    HttpStatusCode.OK,
                    new PagedResponse<EventProgramResponse>([current()], 1, 20, 1, 1)));
    }

    private static string ExtractAntiForgeryToken(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        match.Success.Should().BeTrue("the page must carry an anti-forgery token (FR-117)");
        return match.Groups[1].Value;
    }

    /// <summary>Loads <paramref name="pagePath"/>, then POSTs to <paramref name="postPath"/> with its token.</summary>
    private static async Task<HttpResponseMessage> PostWithTokenAsync(
        HttpClient client,
        string pagePath,
        string postPath)
    {
        var pageHtml = await client.GetStringAsync(pagePath);
        var form = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = ExtractAntiForgeryToken(pageHtml),
        };

        return await client.PostAsync(postPath, new FormUrlEncodedContent(form));
    }

    [Fact]
    public async Task Publish_Draft_LandsOnDetailsWithConfirmationAndPublishedBadge()
    {
        // US5-1: the badge can only flip because the details page re-reads the API.
        var id = Guid.NewGuid();
        var program = Program(id, EventProgramStatusDto.Draft);
        ScriptApi(
            () => program,
            request =>
            {
                if (request.Method != HttpMethod.Post
                    || !request.RequestUri!.AbsolutePath.EndsWith("/publish", StringComparison.Ordinal))
                {
                    return null;
                }

                program = Program(id, EventProgramStatusDto.Published);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            });
        using var client = _fixture.CreateClient();

        var response = await PostWithTokenAsync(
            client, $"/event-programs/{id}", $"/event-programs/{id}/publish");
        var html = await response.Content.ReadAsStringAsync();

        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be(
            $"/event-programs/{id}", "publish lands back on the details page");
        html.Should().Contain("The program is now published.");
        html.Should().Contain("Published", "the badge now reflects the API's new state");
        html.Should().NotContain("action-publish", "a published program cannot be published again");
    }

    [Fact]
    public async Task Publish_Refused_LandsOnDetailsWithThePlainLanguageExplanation()
    {
        // US5-4: raced from another tab — the rejection is a message, never an error page.
        var id = Guid.NewGuid();
        var program = Program(id, EventProgramStatusDto.Draft);
        ScriptApi(
            () => program,
            request => request.Method == HttpMethod.Post
                && request.RequestUri!.AbsolutePath.EndsWith("/publish", StringComparison.Ordinal)
                ? ConflictResponse("The program is cancelled and cannot be published.")
                : null);
        using var client = _fixture.CreateClient();

        // The details page still shows publish (the program is a draft when it loads)...
        var detailsHtml = await client.GetStringAsync($"/event-programs/{id}");
        var token = ExtractAntiForgeryToken(detailsHtml);

        // ...then the second tab cancels it before the coordinator clicks.
        program = Program(id, EventProgramStatusDto.Cancelled);
        var response = await client.PostAsync(
            $"/event-programs/{id}/publish",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
            }));
        var html = await response.Content.ReadAsStringAsync();

        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be($"/event-programs/{id}");
        html.Should().Contain(
            "The program is cancelled and cannot be published.",
            "the coordinator gets the API's explanation (FR-113)");
    }

    [Fact]
    public async Task Cancel_ActsOnlyThroughItsConfirmationPage()
    {
        // US5-2: the GET is a real page that changes nothing; its POST performs the cancel.
        var id = Guid.NewGuid();
        var program = Program(id, EventProgramStatusDto.Published);
        var cancelCalls = 0;
        ScriptApi(
            () => program,
            request =>
            {
                if (request.Method != HttpMethod.Post
                    || !request.RequestUri!.AbsolutePath.EndsWith("/cancel", StringComparison.Ordinal))
                {
                    return null;
                }

                cancelCalls++;
                program = Program(id, EventProgramStatusDto.Cancelled);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            });
        using var client = _fixture.CreateClient();

        var confirmationHtml = await client.GetStringAsync($"/event-programs/{id}/cancel");
        cancelCalls.Should().Be(0, "loading the confirmation page must change nothing (FR-110)");
        confirmationHtml.Should().Contain("This cannot be undone");
        confirmationHtml.Should().Contain("Autumn Tech Days");

        var response = await PostWithTokenAsync(
            client, $"/event-programs/{id}/cancel", $"/event-programs/{id}/cancel");
        var html = await response.Content.ReadAsStringAsync();

        cancelCalls.Should().Be(1);
        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be($"/event-programs/{id}");
        html.Should().Contain("The program is now cancelled.");
        html.Should().Contain("Cancelled", "the badge now reflects the API's new state");
        html.Should().NotContain("action-edit", "a cancelled program offers no edit (US2-2, FR-109)");
    }

    [Fact]
    public async Task Delete_ViaItsConfirmationPage_LandsOnTheCatalogueWithConfirmation()
    {
        // US5-3.
        var id = Guid.NewGuid();
        var program = Program(id, EventProgramStatusDto.Draft);
        ScriptApi(
            () => program,
            request => request.Method == HttpMethod.Delete
                ? new HttpResponseMessage(HttpStatusCode.NoContent)
                : null);
        using var client = _fixture.CreateClient();

        var confirmationHtml = await client.GetStringAsync($"/event-programs/{id}/delete");
        confirmationHtml.Should().Contain("This cannot be undone");

        var response = await PostWithTokenAsync(
            client, $"/event-programs/{id}/delete", $"/event-programs/{id}/delete");
        var html = await response.Content.ReadAsStringAsync();

        response.RequestMessage!.RequestUri!.AbsolutePath.Should().BeOneOf(
            new[] { "/", "/event-programs" }, "delete lands on the catalogue");
        html.Should().Contain("The program was deleted.");
    }

    [Fact]
    public async Task Delete_AlreadyGone_IsTreatedAsDoneWithAWarning()
    {
        // Spec edge case: deleting what no longer exists is the outcome the coordinator wanted.
        var id = Guid.NewGuid();
        var program = Program(id, EventProgramStatusDto.Draft);
        ScriptApi(
            () => program,
            request => request.Method == HttpMethod.Delete
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : null);
        using var client = _fixture.CreateClient();

        var response = await PostWithTokenAsync(
            client, $"/event-programs/{id}/delete", $"/event-programs/{id}/delete");
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, "already-gone is not an error page");
        response.RequestMessage!.RequestUri!.AbsolutePath.Should().BeOneOf(
            new[] { "/", "/event-programs" }, "the coordinator still lands on the catalogue");
        html.Should().Contain("The program had already been removed.");
    }

    [Theory]
    [InlineData("publish")]
    [InlineData("cancel")]
    [InlineData("delete")]
    public async Task LifecyclePost_WithoutAntiForgeryToken_IsRejected(string action)
    {
        // FR-117 on all three: no token, no transition.
        var id = Guid.NewGuid();
        var program = Program(id, EventProgramStatusDto.Published);
        ScriptApi(() => program, _ => null);
        using var client = _fixture.CreateClient();
        var apiCallsBefore = _fixture.ApiRequests.Count;

        var response = await client.PostAsync(
            $"/event-programs/{id}/{action}", new FormUrlEncodedContent([]));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _fixture.ApiRequests.Count.Should().Be(
            apiCallsBefore, "a rejected POST must never reach the API");
    }
}
