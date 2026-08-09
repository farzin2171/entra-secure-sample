using System.Net;
using System.Net.Http.Json;
using FluentAssertions;

namespace EntraSample.Events.IntegrationTests;

/// <summary>
/// User Story 4 acceptance scenarios: filter the catalogue by status (FR-006) and by a
/// case-insensitive free-text match on title or location (FR-007), and permanently delete
/// programs (FR-013). Unrecognised status values are refused with a 400 listing the valid
/// values; a page beyond the last returns an empty list, not an error.
/// </summary>
public class SearchAndDeleteTests : IClassFixture<EventsApiFactory>
{
    private readonly HttpClient _client;

    public SearchAndDeleteTests(EventsApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    private sealed record ProgramResponse(Guid Id, string Title, string Location, string Status);

    private sealed record PagedProgramResponse(
        List<ProgramResponse> Items,
        int Page,
        int PageSize,
        int TotalCount,
        int TotalPages);

    private sealed record ValidationProblemResponse(
        string Type,
        int Status,
        Dictionary<string, string[]> Errors);

    private async Task<ProgramResponse> CreateProgramAsync(string title, string location)
    {
        var starts = DateTimeOffset.UtcNow.AddDays(15);
        var response = await _client.PostAsJsonAsync("/api/event-programs", new
        {
            title,
            description = "Search and delete test subject.",
            location,
            capacity = 20,
            startsAt = starts,
            endsAt = starts.AddHours(2),
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created, "the arrange step needs a valid program");

        return (await response.Content.ReadFromJsonAsync<ProgramResponse>())!;
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("published")]
    [InlineData("cancelled")]
    public async Task StatusFilter_ReturnsOnlyProgramsWithThatStatus(string status)
    {
        var response = await _client.GetAsync($"/api/event-programs?status={status}&pageSize=100");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<PagedProgramResponse>();
        page!.Items.Should().NotBeEmpty("the seed spans all three statuses (FR-018)");
        page.Items.Should().OnlyContain(item => item.Status == status, "FR-006: the filter is an exact status match");
    }

    [Fact]
    public async Task StatusFilter_UnrecognisedValue_Returns400ListingValidValues()
    {
        var response = await _client.GetAsync("/api/event-programs?status=archived");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>();
        problem!.Type.Should().EndWith("validation-error", "FR-017: one consistent error shape");
        problem.Errors.Keys.Should().ContainMatch("*Status");
        var messages = string.Join(" ", problem.Errors.SelectMany(pair => pair.Value));
        messages.Should().ContainAll(["draft", "published", "cancelled"], "the error must list the valid values");
    }

    [Fact]
    public async Task Search_IsCaseInsensitive_AndMatchesTitleOrLocation()
    {
        var byTitle = await CreateProgramAsync("Xyzzy Quantum Retreat", "Ordinary Hall");
        var byLocation = await CreateProgramAsync("Ordinary Meeting", "Xyzzy Bay Center");
        await CreateProgramAsync("Unrelated Workshop", "Elsewhere");

        var response = await _client.GetAsync("/api/event-programs?search=xYzZy&pageSize=100");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<PagedProgramResponse>();
        page!.Items.Select(item => item.Id).Should().BeEquivalentTo(
            [byTitle.Id, byLocation.Id],
            "FR-007: the match is case-insensitive and applies to title OR location");
    }

    [Fact]
    public async Task Delete_ExistingProgram_Returns204AndItVanishesEverywhere()
    {
        var program = await CreateProgramAsync("Delete Target", "Montreal HQ");

        var deleteResponse = await _client.DeleteAsync($"/api/event-programs/{program.Id}");

        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent, "FR-013: deletion is permitted and permanent");

        var getResponse = await _client.GetAsync($"/api/event-programs/{program.Id}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.NotFound, "a deleted program is gone for good");

        var catalogue = await _client.GetFromJsonAsync<PagedProgramResponse>("/api/event-programs?pageSize=100");
        catalogue!.Items.Should().NotContain(item => item.Id == program.Id);
    }

    [Fact]
    public async Task Delete_UnknownId_Returns404()
    {
        var response = await _client.DeleteAsync($"/api/event-programs/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PagePastTheEnd_Returns200WithAnEmptyItemList()
    {
        var response = await _client.GetAsync("/api/event-programs?page=999&pageSize=50");

        response.StatusCode.Should().Be(HttpStatusCode.OK, "a page beyond the last is not an error");
        var page = await response.Content.ReadFromJsonAsync<PagedProgramResponse>();
        page!.Items.Should().BeEmpty();
        page.TotalCount.Should().BeGreaterThanOrEqualTo(6, "the catalogue itself is not empty");
    }
}
