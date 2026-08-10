using System.Net;
using System.Text;
using System.Text.Json;
using EntraSample.Events.Contracts;
using EntraSample.Events.Web.UnitTests.Infrastructure;
using FluentAssertions;

namespace EntraSample.Events.Web.UnitTests.Controllers;

/// <summary>
/// US2 (acceptance scenarios US2-1, US2-2) driven through the full web stack against the
/// scripted API: the details page shows every field and offers exactly the actions legal for
/// the program's status per the legality table (FR-106, FR-109, data-model.md §3), and an
/// unknown identifier becomes the not-found page with a way back to the catalogue (FR-115).
/// </summary>
public class DetailsTests : IClassFixture<WebAppFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly WebAppFixture _fixture;

    public DetailsTests(WebAppFixture fixture)
    {
        _fixture = fixture;
    }

    private static EventProgramResponse Program(Guid id, EventProgramStatusDto status) =>
        new(
            id,
            "Autumn Tech Days",
            "Two days of talks and workshops.",
            "Montreal",
            250,
            new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 10, 2, 17, 0, 0, TimeSpan.Zero),
            status,
            new DateTimeOffset(2026, 9, 1, 8, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 9, 5, 12, 0, 0, TimeSpan.Zero));

    private static HttpResponseMessage ApiProgram(EventProgramResponse program) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(program, Json), Encoding.UTF8, "application/json"),
        };

    private async Task<string> DetailsPageFor(EventProgramStatusDto status)
    {
        var id = Guid.NewGuid();
        _fixture.Script = _ => ApiProgram(Program(id, status));
        using var client = _fixture.CreateClient();

        return await client.GetStringAsync($"/event-programs/{id}");
    }

    [Fact]
    public async Task Details_ShowsEveryField()
    {
        // US2-1: opening a program shows its full details.
        var html = await DetailsPageFor(EventProgramStatusDto.Draft);

        html.Should().Contain("Autumn Tech Days");
        html.Should().Contain("Two days of talks and workshops.");
        html.Should().Contain("Montreal");
        html.Should().Contain("250");
        html.Should().Contain("2026-10-01 09:00", "the start date is shown");
        html.Should().Contain("2026-10-02 17:00", "the end date is shown");
        html.Should().Contain("2026-09-01 08:00", "the creation date is shown");
        html.Should().Contain("2026-09-05 12:00", "the last-updated date is shown");
        html.Should().Contain("Draft", "the status badge is shown");
    }

    [Fact]
    public async Task Details_DraftProgram_OffersEditPublishDelete_NeverCancel()
    {
        // US2-1 + FR-109: draft → edit, publish, delete.
        var html = await DetailsPageFor(EventProgramStatusDto.Draft);

        html.Should().Contain("action-edit");
        html.Should().Contain("action-publish");
        html.Should().Contain("action-delete");
        html.Should().NotContain("action-cancel", "a draft was never published, so there is nothing to cancel");
    }

    [Fact]
    public async Task Details_PublishedProgram_OffersEditCancelDelete_NeverPublish()
    {
        // US2-1 + FR-109: published → edit, cancel, delete.
        var html = await DetailsPageFor(EventProgramStatusDto.Published);

        html.Should().Contain("action-edit");
        html.Should().Contain("action-cancel");
        html.Should().Contain("action-delete");
        html.Should().NotContain("action-publish", "the program is already published");
    }

    [Fact]
    public async Task Details_CancelledProgram_OffersDeleteOnly()
    {
        // US2-2: publish and edit are absent, not present-but-failing.
        var html = await DetailsPageFor(EventProgramStatusDto.Cancelled);

        html.Should().Contain("action-delete");
        html.Should().NotContain("action-edit", "a cancelled program cannot be edited (FR-108)");
        html.Should().NotContain("action-publish", "a cancelled program cannot be published");
        html.Should().NotContain("action-cancel", "a cancelled program is already cancelled");
    }

    [Fact]
    public async Task Details_PublishForm_CarriesAnAntiForgeryToken()
    {
        // FR-117: the one direct state-changing form on this page must carry a token.
        var html = await DetailsPageFor(EventProgramStatusDto.Draft);

        html.Should().Contain("__RequestVerificationToken");
    }

    [Fact]
    public async Task Details_UnknownId_RendersNotFoundWithCatalogueLink()
    {
        // US2-2 edge: a deleted or mistyped identifier is a dead end with a way back (FR-115).
        _fixture.Script = _ => new HttpResponseMessage(HttpStatusCode.NotFound);
        using var client = _fixture.CreateClient();

        var response = await client.GetAsync($"/event-programs/{Guid.NewGuid()}");
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        html.Should().Contain("could not be found");
        html.Should().Contain("Back to the catalogue");
    }

    [Fact]
    public async Task Details_ApiFailure_RendersServiceUnavailableWithoutExceptionDetail()
    {
        _fixture.Script = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent(
                """{"title":"Boom","detail":"secret internals at Namespace.Type.Method()"}""",
                Encoding.UTF8,
                "application/problem+json"),
        };
        using var client = _fixture.CreateClient();

        var response = await client.GetAsync($"/event-programs/{Guid.NewGuid()}");
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        html.Should().Contain("not responding").And.Contain("Try again");
        html.Should().NotContain("secret internals", "no raw API payload may surface (FR-116)");
    }
}
