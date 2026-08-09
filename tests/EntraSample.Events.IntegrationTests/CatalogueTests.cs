using System.Net;
using System.Net.Http.Json;
using FluentAssertions;

namespace EntraSample.Events.IntegrationTests;

/// <summary>
/// User Story 1 acceptance scenarios: create a program, browse the catalogue newest-starting
/// first with paging metadata, retrieve one by id, and boot with a seeded, non-empty catalogue.
/// </summary>
public class CatalogueTests : IClassFixture<EventsApiFactory>
{
    private readonly HttpClient _client;

    public CatalogueTests(EventsApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    private sealed record ProgramResponse(
        Guid Id,
        string Title,
        string? Description,
        string Location,
        int Capacity,
        DateTimeOffset StartsAt,
        DateTimeOffset EndsAt,
        string Status,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt);

    private sealed record PagedProgramResponse(
        List<ProgramResponse> Items,
        int Page,
        int PageSize,
        int TotalCount,
        int TotalPages);

    private static object ValidCreateRequest(string title = "Architecture Deep Dive") => new
    {
        title,
        description = "A hands-on walkthrough of the four-layer sample.",
        location = "Montreal HQ, Room 4B",
        capacity = 40,
        startsAt = DateTimeOffset.UtcNow.AddDays(45),
        endsAt = DateTimeOffset.UtcNow.AddDays(45).AddHours(4),
    };

    [Fact]
    public async Task FreshStart_ServesASeededNonEmptyCatalogue()
    {
        var response = await _client.GetAsync("/api/event-programs?pageSize=100");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<PagedProgramResponse>();
        page!.TotalCount.Should().BeGreaterThanOrEqualTo(6, "FR-018 requires realistic sample data at startup");
        page.Items.Should().NotBeEmpty();
        page.Items.Select(item => item.Status).Distinct()
            .Should().Contain(["draft", "published", "cancelled"], "the seed spans all three statuses");
    }

    [Fact]
    public async Task Create_WithValidDetails_Returns201DraftWithLocationHeader()
    {
        var response = await _client.PostAsJsonAsync("/api/event-programs", ValidCreateRequest());

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<ProgramResponse>();
        created!.Id.Should().NotBeEmpty();
        created.Status.Should().Be("draft");
        created.CreatedAt.Should().Be(created.UpdatedAt);
        response.Headers.Location.Should().NotBeNull();
        response.Headers.Location!.ToString().Should().Contain(created.Id.ToString());
    }

    [Fact]
    public async Task Catalogue_IsOrderedByStartDateDescending_WithPagingMetadata()
    {
        var response = await _client.GetAsync("/api/event-programs?page=1&pageSize=3");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<PagedProgramResponse>();
        page!.Page.Should().Be(1);
        page.PageSize.Should().Be(3);
        page.Items.Should().HaveCountLessThanOrEqualTo(3);
        page.TotalCount.Should().BeGreaterThanOrEqualTo(6);
        page.TotalPages.Should().BeGreaterThanOrEqualTo(2);

        var fullCatalogue = await _client.GetFromJsonAsync<PagedProgramResponse>("/api/event-programs?pageSize=100");
        fullCatalogue!.Items.Should().BeInDescendingOrder(item => item.StartsAt, "FR-005");
    }

    [Fact]
    public async Task GetById_ExistingProgram_ReturnsItsFullDetails()
    {
        var createResponse = await _client.PostAsJsonAsync(
            "/api/event-programs", ValidCreateRequest("Retrieval Target"));
        var created = await createResponse.Content.ReadFromJsonAsync<ProgramResponse>();

        var response = await _client.GetAsync($"/api/event-programs/{created!.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var fetched = await response.Content.ReadFromJsonAsync<ProgramResponse>();
        fetched.Should().BeEquivalentTo(created);
    }
}
