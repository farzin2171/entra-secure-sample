using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EntraSample.Events.Contracts;
using EntraSample.Events.Web.UnitTests.Infrastructure;
using FluentAssertions;

namespace EntraSample.Events.Web.UnitTests.Controllers;

/// <summary>
/// US4 (acceptance scenario US4-1) driven through the full web stack against the scripted API:
/// the edit form arrives pre-populated, a 204 lands back on the catalogue with a confirmation
/// (FR-108, FR-114), a 400 redisplays field-anchored with input intact (FR-112), a 409 becomes
/// the details page with the API's plain-language explanation (FR-113), and a cancelled
/// program never gets a form at all (FR-108, FR-109).
/// </summary>
public class EditTests : IClassFixture<WebAppFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly WebAppFixture _fixture;

    public EditTests(WebAppFixture fixture)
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

    private static Dictionary<string, string> EditedForm() =>
        new()
        {
            ["Title"] = "Autumn Tech Days",
            ["Description"] = "Two days of talks.",
            ["Location"] = "Quebec City",
            ["Capacity"] = "250",
            ["StartsAt"] = "2026-10-01T09:00",
            ["EndsAt"] = "2026-10-02T17:00",
        };

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, object body) =>
        new(statusCode)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(body, body.GetType(), Json), Encoding.UTF8, "application/json"),
        };

    /// <summary>
    /// Scripts the API around one program: GET by id serves it, the catalogue search serves a
    /// one-program page, and the PUT answers as the test dictates.
    /// </summary>
    private void ScriptApi(
        EventProgramResponse program,
        Func<HttpRequestMessage, HttpResponseMessage>? onPut = null)
    {
        _fixture.Script = request =>
        {
            if (request.Method == HttpMethod.Put)
            {
                return onPut!(request);
            }

            return request.RequestUri!.AbsolutePath.EndsWith($"/{program.Id}", StringComparison.Ordinal)
                ? JsonResponse(HttpStatusCode.OK, program)
                : JsonResponse(
                    HttpStatusCode.OK,
                    new PagedResponse<EventProgramResponse>([program], 1, 20, 1, 1));
        };
    }

    private static string ExtractAntiForgeryToken(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        match.Success.Should().BeTrue("the form must carry an anti-forgery token (FR-117)");
        return match.Groups[1].Value;
    }

    /// <summary>GETs the edit form, then POSTs it with a valid token and the given fields.</summary>
    private static async Task<HttpResponseMessage> SubmitAsync(
        HttpClient client,
        Guid id,
        Dictionary<string, string> fields)
    {
        var formHtml = await client.GetStringAsync($"/event-programs/{id}/edit");
        var form = new Dictionary<string, string>(fields)
        {
            ["__RequestVerificationToken"] = ExtractAntiForgeryToken(formHtml),
        };

        return await client.PostAsync($"/event-programs/{id}/edit", new FormUrlEncodedContent(form));
    }

    [Fact]
    public async Task EditForm_ArrivesPrePopulated()
    {
        var program = Program(Guid.NewGuid(), EventProgramStatusDto.Draft);
        ScriptApi(program);
        using var client = _fixture.CreateClient();

        var html = await client.GetStringAsync($"/event-programs/{program.Id}/edit");

        html.Should().Contain("value=\"Autumn Tech Days\"", "the form is pre-populated (FR-108)");
        html.Should().Contain("value=\"Montreal\"");
        html.Should().Contain("value=\"250\"");
        html.Should().Contain("Two days of talks.");
        html.Should().Contain("2026-10-01T09:00", "the start date is pre-populated");
    }

    [Fact]
    public async Task Edit_ValidSubmission_LandsOnTheCatalogueWithAConfirmation()
    {
        // US4-1: the change is accepted and the coordinator sees it confirmed by name (FR-114).
        var program = Program(Guid.NewGuid(), EventProgramStatusDto.Draft);
        ScriptApi(program, onPut: _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var client = _fixture.CreateClient();

        var response = await SubmitAsync(client, program.Id, EditedForm());
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.RequestMessage!.RequestUri!.AbsolutePath.Should().BeOneOf(
            new[] { "/", "/event-programs" }, "PRG lands on the catalogue");
        html.Should().Contain("Program &quot;Autumn Tech Days&quot; was updated.");
        _fixture.ApiRequests.Should().Contain(
            request => request.Method == HttpMethod.Put
                && request.RequestUri!.AbsolutePath.EndsWith($"/{program.Id}", StringComparison.Ordinal),
            "the replacement must reach the API as a PUT to the program");
    }

    [Fact]
    public async Task Edit_ApiValidationFailure_RedisplaysWithFieldAnchoredErrorsAndInputIntact()
    {
        var program = Program(Guid.NewGuid(), EventProgramStatusDto.Draft);
        ScriptApi(program, onPut: _ => JsonResponse(HttpStatusCode.BadRequest, new
        {
            title = "One or more validation errors occurred.",
            errors = new Dictionary<string, string[]>
            {
                ["EndsAt"] = ["End must be after start."],
            },
        }));
        using var client = _fixture.CreateClient();

        var response = await SubmitAsync(client, program.Id, EditedForm());
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, "a rejected form is redisplayed, not redirected");
        html.Should().MatchRegex(
            """data-valmsg-for="EndsAt"[^>]*>End must be after start\.""",
            "the API's message must anchor to the field it concerns (FR-112)");
        html.Should().Contain("value=\"Quebec City\"", "the coordinator's edited input is preserved");
    }

    [Fact]
    public async Task Edit_Conflict_LandsOnDetailsWithThePlainLanguageExplanation()
    {
        // Scenario: the program was cancelled from another tab between load and save (FR-113).
        var program = Program(Guid.NewGuid(), EventProgramStatusDto.Published);
        ScriptApi(program, onPut: _ => JsonResponse(HttpStatusCode.Conflict, new
        {
            title = "Conflict",
            detail = "The program is cancelled and can no longer be edited.",
        }));
        using var client = _fixture.CreateClient();

        var response = await SubmitAsync(client, program.Id, EditedForm());
        var html = await response.Content.ReadAsStringAsync();

        response.RequestMessage!.RequestUri!.AbsolutePath
            .Should().Be($"/event-programs/{program.Id}", "the conflict lands on the details page");
        html.Should().Contain(
            "The program is cancelled and can no longer be edited.",
            "the coordinator gets the API's explanation, not an error page (FR-113)");
    }

    [Fact]
    public async Task Edit_CancelledProgram_NeverGetsAForm()
    {
        // FR-108: the edit route itself refuses, mirroring the details page hiding the action.
        var program = Program(Guid.NewGuid(), EventProgramStatusDto.Cancelled);
        ScriptApi(program);
        using var client = _fixture.CreateClient();

        var response = await client.GetAsync($"/event-programs/{program.Id}/edit");
        var html = await response.Content.ReadAsStringAsync();

        response.RequestMessage!.RequestUri!.AbsolutePath
            .Should().Be($"/event-programs/{program.Id}", "the coordinator is sent to the details page");
        html.Should().Contain("A cancelled program cannot be edited.");
        html.Should().NotContain("id=\"Title\"", "no editable field may be offered");
    }

    [Fact]
    public async Task Edit_ProgramDeletedMeanwhile_RendersNotFound()
    {
        var program = Program(Guid.NewGuid(), EventProgramStatusDto.Draft);
        ScriptApi(program, onPut: _ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var client = _fixture.CreateClient();

        var response = await SubmitAsync(client, program.Id, EditedForm());
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        html.Should().Contain("could not be found");
        html.Should().Contain("Back to the catalogue");
    }
}
