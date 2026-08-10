using System.Net;
using System.Text;
using System.Text.Json;
using EntraSample.Events.Contracts;
using EntraSample.Events.Web.UnitTests.Infrastructure;
using FluentAssertions;

namespace EntraSample.Events.Web.UnitTests.Controllers;

/// <summary>
/// US1 (acceptance scenarios US1-1..US1-5) driven through the full web stack against the
/// scripted API: the catalogue lists in the API's order, pager links carry the whole view,
/// a page beyond the last stays usable, and an unreachable API becomes the service-unavailable
/// page with no exception detail (FR-101..FR-105, FR-115, FR-116).
/// </summary>
public class IndexTests : IClassFixture<WebAppFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly WebAppFixture _fixture;

    public IndexTests(WebAppFixture fixture)
    {
        _fixture = fixture;
    }

    private static EventProgramResponse Program(string title, string location, EventProgramStatusDto status) =>
        new(
            Guid.NewGuid(),
            title,
            "",
            location,
            100,
            new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 10, 2, 17, 0, 0, TimeSpan.Zero),
            status,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch);

    private static HttpResponseMessage ApiPage(
        IReadOnlyList<EventProgramResponse> items, int page, int pageSize, int totalCount, int totalPages)
    {
        var body = JsonSerializer.Serialize(
            new PagedResponse<EventProgramResponse>(items, page, pageSize, totalCount, totalPages), Json);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
    }

    [Fact]
    public async Task Index_RendersProgramsInTheApisOrder()
    {
        // US1-1: the API orders most-recently-starting first; the page preserves that order.
        _fixture.Script = _ => ApiPage(
            [
                Program("Winter Summit", "Toronto", EventProgramStatusDto.Published),
                Program("Autumn Tech Days", "Montreal", EventProgramStatusDto.Draft),
            ],
            page: 1, pageSize: 20, totalCount: 2, totalPages: 1);
        using var client = _fixture.CreateClient();

        var response = await client.GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        html.Should().Contain("Winter Summit").And.Contain("Autumn Tech Days");
        html.IndexOf("Winter Summit", StringComparison.Ordinal)
            .Should().BeLessThan(
                html.IndexOf("Autumn Tech Days", StringComparison.Ordinal),
                "the catalogue preserves the API's ordering");
        html.Should().Contain("Toronto").And.Contain("Montreal");
        html.Should().Contain("Published").And.Contain("Draft");
    }

    [Fact]
    public async Task Index_PagerLinks_CarryFilterAndSearch()
    {
        // US1-2 + US1-5: moving between pages keeps the coordinator's whole view in the address.
        _fixture.Script = _ => ApiPage(
            [Program("Autumn Tech Days", "Montreal", EventProgramStatusDto.Published)],
            page: 1, pageSize: 20, totalCount: 30, totalPages: 2);
        using var client = _fixture.CreateClient();

        var html = await client.GetStringAsync("/?status=published&search=tech");

        html.Should().Contain("Page 1 of 2");
        html.Should().MatchRegex(
            """href="[^"]*status=published[^"]*"[^>]*>Next""",
            "the next-page link must re-emit the status filter (FR-105)");
        html.Should().Contain("search=tech");
        html.Should().Contain("page=2");
    }

    [Fact]
    public async Task Index_PassesTheAddressBarQueryToTheApi()
    {
        // US1-3 + US1-4: the applied filter and search reach the API and stay visible as applied.
        _fixture.Script = _ => ApiPage([], 1, 20, 0, 0);
        using var client = _fixture.CreateClient();

        var html = await client.GetStringAsync("/?status=draft&search=montreal");

        var apiQuery = _fixture.ApiRequests[^1].RequestUri!.Query;
        apiQuery.Should().Contain("status=draft").And.Contain("search=montreal");
        html.Should().Contain("""value="draft" selected""", "the filter remains visible as applied");
        html.Should().Contain("value=\"montreal\"", "the search term remains visible as applied");
    }

    [Fact]
    public async Task Index_PageBeyondTheLast_ShowsEmptyStateWithUsablePager()
    {
        _fixture.Script = _ => ApiPage([], page: 9, pageSize: 20, totalCount: 3, totalPages: 1);
        using var client = _fixture.CreateClient();

        var response = await client.GetAsync("/?page=9");
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, "a page past the end is not an error");
        html.Should().Contain("no programs on this page");
        html.Should().Contain("Previous", "the paging controls must remain usable");
        html.Should().NotContain("page=8", "previous points back into range, not one step into the void");
    }

    [Fact]
    public async Task Index_EmptyCatalogue_InvitesCreatingTheFirstProgram()
    {
        _fixture.Script = _ => ApiPage([], 1, 20, 0, 0);
        using var client = _fixture.CreateClient();

        var html = await client.GetStringAsync("/");

        html.Should().Contain("no programs yet");
        html.Should().Contain("Create the first program");
    }

    [Fact]
    public async Task Index_FilterMatchedNothing_OffersToClearTheFilter()
    {
        _fixture.Script = _ => ApiPage([], 1, 20, 0, 0);
        using var client = _fixture.CreateClient();

        var html = await client.GetStringAsync("/?search=nomatch");

        html.Should().Contain("Nothing matched");
        html.Should().Contain("Clear the filter");
        html.Should().NotContain("no programs yet", "the two empty states must be distinct");
    }

    [Fact]
    public async Task Index_ApiFailure_RendersServiceUnavailableWithoutExceptionDetail()
    {
        _fixture.Script = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent(
                """{"title":"Boom","detail":"secret internals at Namespace.Type.Method()"}""",
                Encoding.UTF8,
                "application/problem+json"),
        };
        using var client = _fixture.CreateClient();

        var response = await client.GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        html.Should().Contain("not responding", "the coordinator gets an explanation and a retry link");
        html.Should().Contain("Try again");
        html.Should().NotContain("secret internals", "no raw API payload may surface (FR-116)");
        html.Should().NotContain("Exception", "no exception detail may surface (FR-116)");
    }
}
