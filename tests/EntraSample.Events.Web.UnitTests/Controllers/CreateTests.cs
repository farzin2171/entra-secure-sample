using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EntraSample.Events.Contracts;
using EntraSample.Events.Web.UnitTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EntraSample.Events.Web.UnitTests.Controllers;

/// <summary>
/// US3 (acceptance scenarios US3-1, US3-2) driven through the full web stack against the
/// scripted API: a valid submission lands back on the catalogue via POST-redirect-GET with a
/// confirmation naming the program (FR-107, FR-114); a 400 redisplays the form with the API's
/// messages anchored to their fields and every value preserved (FR-111, FR-112); and a POST
/// without its anti-forgery token is rejected outright (FR-117, edge case "form submitted
/// twice").
/// </summary>
public class CreateTests : IClassFixture<WebAppFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly WebAppFixture _fixture;

    public CreateTests(WebAppFixture fixture)
    {
        _fixture = fixture;
    }

    private static Dictionary<string, string> ValidForm() =>
        new()
        {
            ["Title"] = "Autumn Tech Days",
            ["Description"] = "Two days of talks.",
            ["Location"] = "Montreal",
            ["Capacity"] = "250",
            ["StartsAt"] = "2026-10-01T09:00",
            ["EndsAt"] = "2026-10-02T17:00",
        };

    private static EventProgramResponse CreatedProgram() =>
        new(
            Guid.NewGuid(),
            "Autumn Tech Days",
            "Two days of talks.",
            "Montreal",
            250,
            new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 10, 2, 17, 0, 0, TimeSpan.Zero),
            EventProgramStatusDto.Draft,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch);

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, object body) =>
        new(statusCode)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(body, body.GetType(), Json), Encoding.UTF8, "application/json"),
        };

    /// <summary>Answers the create POST as scripted and any catalogue reload with an empty page.</summary>
    private void ScriptApi(Func<HttpRequestMessage, HttpResponseMessage> onPost)
    {
        _fixture.Script = request => request.Method == HttpMethod.Post
            ? onPost(request)
            : JsonResponse(
                HttpStatusCode.OK,
                new PagedResponse<EventProgramResponse>([CreatedProgram()], 1, 20, 1, 1));
    }

    private static string ExtractAntiForgeryToken(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        match.Success.Should().BeTrue("the form must carry an anti-forgery token (FR-117)");
        return match.Groups[1].Value;
    }

    /// <summary>GETs the form, then POSTs it with a valid token and the given fields.</summary>
    private static async Task<HttpResponseMessage> SubmitAsync(
        HttpClient client,
        Dictionary<string, string> fields)
    {
        var formHtml = await client.GetStringAsync("/event-programs/create");
        var form = new Dictionary<string, string>(fields)
        {
            ["__RequestVerificationToken"] = ExtractAntiForgeryToken(formHtml),
        };

        return await client.PostAsync("/event-programs/create", new FormUrlEncodedContent(form));
    }

    [Fact]
    public async Task CreateForm_RendersEveryFieldEmpty()
    {
        using var client = _fixture.CreateClient();

        var html = await client.GetStringAsync("/event-programs/create");

        html.Should().Contain("id=\"Title\"").And.Contain("id=\"Description\"")
            .And.Contain("id=\"Location\"").And.Contain("id=\"Capacity\"")
            .And.Contain("id=\"StartsAt\"").And.Contain("id=\"EndsAt\"");
        html.Should().NotContain("field-validation-error", "an untouched form shows no errors");
    }

    [Fact]
    public async Task Create_ValidSubmission_AnswersSeeOtherToTheCatalogue()
    {
        // US3-1, the PRG half: the browser is told to GET the catalogue (research R7).
        ScriptApi(_ => JsonResponse(HttpStatusCode.Created, CreatedProgram()));
        using var client = _fixture.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await SubmitAsync(client, ValidForm());

        response.StatusCode.Should().Be(HttpStatusCode.SeeOther);
        response.Headers.Location!.OriginalString.Should().BeOneOf("/", "/event-programs");
        _fixture.ApiRequests.Should().Contain(
            request => request.Method == HttpMethod.Post,
            "the submission must reach the API");
    }

    [Fact]
    public async Task Create_ValidSubmission_LandsOnTheCatalogueWithAFlashNamingTheProgram()
    {
        // US3-1, followed through the redirect: the confirmation names the program (FR-114).
        ScriptApi(_ => JsonResponse(HttpStatusCode.Created, CreatedProgram()));
        using var client = _fixture.CreateClient();

        var response = await SubmitAsync(client, ValidForm());
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.RequestMessage!.RequestUri!.AbsolutePath.Should().BeOneOf(
            new[] { "/", "/event-programs" }, "PRG lands on the catalogue");
        html.Should().Contain("Program &quot;Autumn Tech Days&quot; was created.");
    }

    [Fact]
    public async Task Create_ApiValidationFailure_RedisplaysWithFieldAnchoredErrorsAndInputIntact()
    {
        // US3-2: the message sits on the date field and nothing the coordinator typed is lost.
        ScriptApi(_ => JsonResponse(HttpStatusCode.BadRequest, new
        {
            title = "One or more validation errors occurred.",
            errors = new Dictionary<string, string[]>
            {
                ["EndsAt"] = ["End must be after start."],
            },
        }));
        using var client = _fixture.CreateClient();

        var response = await SubmitAsync(client, ValidForm());
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, "a rejected form is redisplayed, not redirected");
        html.Should().MatchRegex(
            """data-valmsg-for="EndsAt"[^>]*>End must be after start\.""",
            "the API's message must anchor to the field it concerns (FR-112)");
        html.Should().Contain("value=\"Autumn Tech Days\"", "submitted input is preserved (FR-111)");
        html.Should().Contain("value=\"Montreal\"");
        html.Should().Contain("value=\"250\"");
        html.Should().Contain("Two days of talks.");
    }

    [Fact]
    public async Task Create_IncompleteForm_IsRejectedLocally_WithoutCallingTheApi()
    {
        // The annotations mirror the API (FR-111): an empty title never leaves the web app.
        ScriptApi(_ => JsonResponse(HttpStatusCode.Created, CreatedProgram()));
        using var client = _fixture.CreateClient();
        var apiCallsBefore = _fixture.ApiRequests.Count;

        var form = ValidForm();
        form["Title"] = "";
        var response = await SubmitAsync(client, form);
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        html.Should().MatchRegex("""data-valmsg-for="Title"[^>]*>""");
        _fixture.ApiRequests.Count.Should().Be(apiCallsBefore, "a locally invalid form must not reach the API");
    }

    [Fact]
    public async Task Create_PostWithoutAntiForgeryToken_IsRejected()
    {
        // FR-117 + edge case "form submitted twice": no token, no state change.
        ScriptApi(_ => JsonResponse(HttpStatusCode.Created, CreatedProgram()));
        using var client = _fixture.CreateClient();
        var apiCallsBefore = _fixture.ApiRequests.Count;

        var response = await client.PostAsync(
            "/event-programs/create", new FormUrlEncodedContent(ValidForm()));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _fixture.ApiRequests.Count.Should().Be(apiCallsBefore, "a rejected POST must never reach the API");
    }
}
