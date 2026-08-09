using System.Net;
using System.Net.Http.Json;
using FluentAssertions;

namespace EntraSample.Events.IntegrationTests;

/// <summary>
/// User Story 2 acceptance scenarios: updates persist and advance the modification timestamp,
/// and every class of invalid input is refused with a 400 problem document that names exactly
/// which fields are wrong (FR-009, FR-014..FR-017).
/// </summary>
public class ValidationAndUpdateTests : IClassFixture<EventsApiFactory>
{
    private readonly HttpClient _client;

    public ValidationAndUpdateTests(EventsApiFactory factory)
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

    private sealed record ValidationProblemResponse(
        string Type,
        string Title,
        int Status,
        string? Detail,
        Dictionary<string, string[]> Errors);

    private static object ProgramBody(
        string title = "Quarterly Planning Workshop",
        string? description = "Roadmap alignment for the next quarter.",
        string location = "Montreal HQ, Room 2A",
        int capacity = 25,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null)
    {
        var starts = startsAt ?? DateTimeOffset.UtcNow.AddDays(30);

        return new
        {
            title,
            description,
            location,
            capacity,
            startsAt = starts,
            endsAt = endsAt ?? starts.AddHours(3),
        };
    }

    private async Task<ProgramResponse> CreateProgramAsync(string title = "Update Target")
    {
        var response = await _client.PostAsJsonAsync("/api/event-programs", ProgramBody(title));
        response.StatusCode.Should().Be(HttpStatusCode.Created, "the arrange step needs a valid program");

        return (await response.Content.ReadFromJsonAsync<ProgramResponse>())!;
    }

    private static async Task<ValidationProblemResponse> ReadValidationProblemAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>();
        problem!.Type.Should().EndWith("validation-error", "FR-017: one consistent error shape for every validation failure");
        problem.Errors.Should().NotBeEmpty("FR-017: the problem document names the failing fields");

        return problem;
    }

    [Fact]
    public async Task Update_WithValidDetails_PersistsAndAdvancesUpdatedAt()
    {
        var created = await CreateProgramAsync();
        var newStarts = DateTimeOffset.UtcNow.AddDays(60);

        var updateResponse = await _client.PutAsJsonAsync(
            $"/api/event-programs/{created.Id}",
            ProgramBody(
                title: "Update Target (rescheduled)",
                description: "Now with a corrected description.",
                capacity: 80,
                startsAt: newStarts,
                endsAt: newStarts.AddHours(6)));

        updateResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var fetched = await _client.GetFromJsonAsync<ProgramResponse>($"/api/event-programs/{created.Id}");
        fetched!.Title.Should().Be("Update Target (rescheduled)");
        fetched.Description.Should().Be("Now with a corrected description.");
        fetched.Capacity.Should().Be(80);
        fetched.StartsAt.Should().Be(newStarts);
        fetched.CreatedAt.Should().Be(created.CreatedAt, "FR-004: the creation timestamp is immutable");
        fetched.UpdatedAt.Should().BeAfter(created.UpdatedAt, "FR-004: every successful mutation advances UpdatedAt");
    }

    [Fact]
    public async Task Update_EndNotStrictlyAfterStart_Returns400NamingBothDateFields()
    {
        var created = await CreateProgramAsync("Date Order Target");
        var starts = DateTimeOffset.UtcNow.AddDays(10);

        var response = await _client.PutAsJsonAsync(
            $"/api/event-programs/{created.Id}",
            ProgramBody(startsAt: starts, endsAt: starts.AddHours(-1)));

        var problem = await ReadValidationProblemAsync(response);
        problem.Errors.Keys.Should().ContainMatch("*StartsAt", "FR-014 names both date fields");
        problem.Errors.Keys.Should().ContainMatch("*EndsAt", "FR-014 names both date fields");
    }

    [Fact]
    public async Task Create_WithPastStartDate_Returns400NamingStartsAt()
    {
        var pastStart = DateTimeOffset.UtcNow.AddDays(-2);

        var response = await _client.PostAsJsonAsync(
            "/api/event-programs",
            ProgramBody(startsAt: pastStart, endsAt: pastStart.AddHours(3)));

        var problem = await ReadValidationProblemAsync(response);
        problem.Errors.Keys.Should().ContainMatch("*StartsAt", "FR-015 rejects a past start at creation time");
    }

    [Fact]
    public async Task Update_WithPastStartDate_IsPermitted()
    {
        var created = await CreateProgramAsync("Already Underway");
        var pastStart = DateTimeOffset.UtcNow.AddHours(-2);

        var response = await _client.PutAsJsonAsync(
            $"/api/event-programs/{created.Id}",
            ProgramBody(startsAt: pastStart, endsAt: pastStart.AddHours(6)));

        response.StatusCode.Should().Be(
            HttpStatusCode.NoContent, "FR-015 applies at creation only — an in-flight program stays editable");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100001)]
    public async Task Update_WithInvalidCapacity_Returns400NamingCapacity(int capacity)
    {
        var created = await CreateProgramAsync($"Capacity Target {capacity}");

        var response = await _client.PutAsJsonAsync(
            $"/api/event-programs/{created.Id}",
            ProgramBody(capacity: capacity));

        var problem = await ReadValidationProblemAsync(response);
        problem.Errors.Keys.Should().ContainMatch("*Capacity", "FR-016 bounds capacity to 1..100000");
    }

    [Theory]
    [InlineData("", "Title")]
    [InlineData("   ", "Title")]
    public async Task Update_WithBlankTitle_Returns400NamingTitle(string title, string expectedField)
    {
        var created = await CreateProgramAsync("Blank Title Target");

        var response = await _client.PutAsJsonAsync(
            $"/api/event-programs/{created.Id}",
            ProgramBody(title: title));

        var problem = await ReadValidationProblemAsync(response);
        problem.Errors.Keys.Should().ContainMatch($"*{expectedField}");
    }

    [Fact]
    public async Task Update_WithOverlongTitle_Returns400NamingTitle()
    {
        var created = await CreateProgramAsync("Long Title Target");

        var response = await _client.PutAsJsonAsync(
            $"/api/event-programs/{created.Id}",
            ProgramBody(title: new string('t', 201)));

        var problem = await ReadValidationProblemAsync(response);
        problem.Errors.Keys.Should().ContainMatch("*Title", "FR-016 caps the title at 200 characters");
    }

    [Fact]
    public async Task Update_WithOverlongDescription_Returns400NamingDescription()
    {
        var created = await CreateProgramAsync("Long Description Target");

        var response = await _client.PutAsJsonAsync(
            $"/api/event-programs/{created.Id}",
            ProgramBody(description: new string('d', 2001)));

        var problem = await ReadValidationProblemAsync(response);
        problem.Errors.Keys.Should().ContainMatch("*Description", "FR-016 caps the description at 2000 characters");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Update_WithBlankLocation_Returns400NamingLocation(string location)
    {
        var created = await CreateProgramAsync("Blank Location Target");

        var response = await _client.PutAsJsonAsync(
            $"/api/event-programs/{created.Id}",
            ProgramBody(location: location));

        var problem = await ReadValidationProblemAsync(response);
        problem.Errors.Keys.Should().ContainMatch("*Location");
    }

    [Fact]
    public async Task Update_WithOverlongLocation_Returns400NamingLocation()
    {
        var created = await CreateProgramAsync("Long Location Target");

        var response = await _client.PutAsJsonAsync(
            $"/api/event-programs/{created.Id}",
            ProgramBody(location: new string('l', 201)));

        var problem = await ReadValidationProblemAsync(response);
        problem.Errors.Keys.Should().ContainMatch("*Location", "FR-016 caps the location at 200 characters");
    }

    [Fact]
    public async Task Update_UnknownId_Returns404()
    {
        var response = await _client.PutAsJsonAsync(
            $"/api/event-programs/{Guid.NewGuid()}",
            ProgramBody());

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
