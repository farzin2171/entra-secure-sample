using System.Net;
using System.Net.Http.Json;
using FluentAssertions;

namespace EntraSample.Events.IntegrationTests;

/// <summary>
/// User Story 3 acceptance scenarios: publish and cancel through dedicated endpoints with
/// precise state-conflict semantics (FR-010..FR-012) — every permitted transition returns 204,
/// every forbidden one returns 409 with the state-conflict problem type, and a cancelled
/// program stays visible in the catalogue but becomes read-only.
/// </summary>
public class LifecycleTests : IClassFixture<EventsApiFactory>
{
    private readonly HttpClient _client;

    public LifecycleTests(EventsApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    private sealed record ProgramResponse(Guid Id, string Title, string Status);

    private sealed record PagedProgramResponse(List<ProgramResponse> Items, int TotalCount);

    private sealed record ProblemResponse(string Type, string Title, int Status, string? Detail);

    private async Task<ProgramResponse> CreateDraftAsync(string title)
    {
        var starts = DateTimeOffset.UtcNow.AddDays(20);
        var response = await _client.PostAsJsonAsync("/api/event-programs", new
        {
            title,
            description = "Lifecycle test subject.",
            location = "Montreal HQ, Room 1C",
            capacity = 30,
            startsAt = starts,
            endsAt = starts.AddHours(2),
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created, "the arrange step needs a valid draft");

        return (await response.Content.ReadFromJsonAsync<ProgramResponse>())!;
    }

    private async Task<string> GetStatusAsync(Guid id)
    {
        var program = await _client.GetFromJsonAsync<ProgramResponse>($"/api/event-programs/{id}");

        return program!.Status;
    }

    private static async Task AssertStateConflictAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        problem!.Type.Should().EndWith("state-conflict", "FR-012: forbidden transitions are state conflicts, not validation errors");
    }

    [Fact]
    public async Task Publish_Draft_Returns204AndTheProgramBecomesPublished()
    {
        var draft = await CreateDraftAsync("Publish Target");

        var response = await _client.PostAsync($"/api/event-programs/{draft.Id}/publish", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, "FR-010: a draft can be published");
        (await GetStatusAsync(draft.Id)).Should().Be("published");
    }

    [Fact]
    public async Task Publish_AlreadyPublishedProgram_Returns409StateConflict()
    {
        var draft = await CreateDraftAsync("Double Publish Target");
        await _client.PostAsync($"/api/event-programs/{draft.Id}/publish", content: null);

        var response = await _client.PostAsync($"/api/event-programs/{draft.Id}/publish", content: null);

        await AssertStateConflictAsync(response);
        (await GetStatusAsync(draft.Id)).Should().Be("published", "the failed transition must not change the status");
    }

    [Fact]
    public async Task Cancel_PublishedProgram_Returns204AndItStaysVisibleInTheCatalogue()
    {
        var draft = await CreateDraftAsync("Cancel Visibility Target");
        await _client.PostAsync($"/api/event-programs/{draft.Id}/publish", content: null);

        var response = await _client.PostAsync($"/api/event-programs/{draft.Id}/cancel", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, "FR-011: a published program can be cancelled");
        (await GetStatusAsync(draft.Id)).Should().Be("cancelled");

        var catalogue = await _client.GetFromJsonAsync<PagedProgramResponse>("/api/event-programs?pageSize=100");
        catalogue!.Items.Should().Contain(
            item => item.Id == draft.Id, "a cancelled program remains visible as a record");
    }

    [Fact]
    public async Task Cancel_AlreadyCancelledProgram_Returns409StateConflict()
    {
        var draft = await CreateDraftAsync("Double Cancel Target");
        await _client.PostAsync($"/api/event-programs/{draft.Id}/cancel", content: null);

        var response = await _client.PostAsync($"/api/event-programs/{draft.Id}/cancel", content: null);

        await AssertStateConflictAsync(response);
    }

    [Fact]
    public async Task Update_CancelledProgram_Returns409StateConflict()
    {
        var draft = await CreateDraftAsync("Read-Only Target");
        await _client.PostAsync($"/api/event-programs/{draft.Id}/cancel", content: null);
        var starts = DateTimeOffset.UtcNow.AddDays(25);

        var response = await _client.PutAsJsonAsync($"/api/event-programs/{draft.Id}", new
        {
            title = "Attempted rename",
            description = "Should never persist.",
            location = "Anywhere",
            capacity = 10,
            startsAt = starts,
            endsAt = starts.AddHours(1),
        });

        await AssertStateConflictAsync(response);
        var fetched = await _client.GetFromJsonAsync<ProgramResponse>($"/api/event-programs/{draft.Id}");
        fetched!.Title.Should().Be("Read-Only Target", "a cancelled program is read-only");
    }

    [Fact]
    public async Task Publish_UnknownId_Returns404()
    {
        var response = await _client.PostAsync($"/api/event-programs/{Guid.NewGuid()}/publish", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Cancel_UnknownId_Returns404()
    {
        var response = await _client.PostAsync($"/api/event-programs/{Guid.NewGuid()}/cancel", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
