using System.Net;
using System.Text.Json;
using EntraSample.Events.Client;
using EntraSample.Events.Contracts;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace EntraSample.Events.Web.UnitTests.Client;

/// <summary>
/// Drives every row of the client contract's outcome-classification table through a stubbed
/// handler (contract: event-program-api-client.md). The invariant under test: whatever the
/// transport does, the caller sees exactly one <see cref="ApiResult"/> state and never an
/// exception, status code, or raw body (FR-116) — except caller-initiated cancellation, which
/// propagates.
/// </summary>
public class EventProgramApiClientTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly EventProgramResponse SampleProgram = new(
        Guid.Parse("11111111-1111-1111-1111-111111111111"),
        "Autumn Tech Days",
        "Two days of talks.",
        "Montreal",
        150,
        new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.FromHours(-4)),
        new DateTimeOffset(2026, 10, 2, 17, 0, 0, TimeSpan.FromHours(-4)),
        EventProgramStatusDto.Draft,
        new DateTimeOffset(2026, 8, 1, 12, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 8, 1, 12, 0, 0, TimeSpan.Zero));

    private static readonly CreateEventProgramRequest SampleCreate = new(
        "Autumn Tech Days",
        "Two days of talks.",
        "Montreal",
        150,
        new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.FromHours(-4)),
        new DateTimeOffset(2026, 10, 2, 17, 0, 0, TimeSpan.FromHours(-4)));

    private static readonly UpdateEventProgramRequest SampleUpdate = new(
        "Autumn Tech Days",
        "Two days of talks.",
        "Quebec City",
        200,
        new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.FromHours(-4)),
        new DateTimeOffset(2026, 10, 2, 17, 0, 0, TimeSpan.FromHours(-4)));

    private static EventProgramApiClient CreateClient(StubHttpMessageHandler handler) =>
        new(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.test/") },
            NullLogger<EventProgramApiClient>.Instance);

    [Fact]
    public async Task SearchAsync_On200_ReturnsSuccessWithPage()
    {
        var page = new PagedResponse<EventProgramResponse>([SampleProgram], 1, 20, 1, 1);
        var handler = StubHttpMessageHandler.Responding(
            HttpStatusCode.OK, JsonSerializer.Serialize(page, Json));
        var client = CreateClient(handler);

        var result = await client.SearchAsync(new CatalogueQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.Items.Should().ContainSingle().Which.Should().Be(SampleProgram);
    }

    [Fact]
    public async Task SearchAsync_EncodesQueryIntoRequestUri()
    {
        var page = new PagedResponse<EventProgramResponse>([], 2, 20, 0, 0);
        var handler = StubHttpMessageHandler.Responding(
            HttpStatusCode.OK, JsonSerializer.Serialize(page, Json));
        var client = CreateClient(handler);

        await client.SearchAsync(
            new CatalogueQuery
            {
                Status = EventProgramStatusDto.Published,
                Search = "tech days",
                Page = 2,
                PageSize = 10,
            },
            CancellationToken.None);

        var query = handler.LastRequest!.RequestUri!.Query;
        query.Should().Contain("page=2");
        query.Should().Contain("pageSize=10");
        query.Should().Contain("status=published");
        query.Should().Contain("search=tech%20days");
    }

    [Fact]
    public async Task GetByIdAsync_On200_ReturnsSuccessWithProgram()
    {
        var handler = StubHttpMessageHandler.Responding(
            HttpStatusCode.OK, JsonSerializer.Serialize(SampleProgram, Json));
        var client = CreateClient(handler);

        var result = await client.GetByIdAsync(SampleProgram.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(SampleProgram);
        handler.LastRequest!.RequestUri!.AbsolutePath
            .Should().Be($"/api/event-programs/{SampleProgram.Id}");
    }

    [Fact]
    public async Task CreateAsync_On201_ReturnsSuccessWithCreatedProgram()
    {
        var handler = StubHttpMessageHandler.Responding(
            HttpStatusCode.Created, JsonSerializer.Serialize(SampleProgram, Json));
        var client = CreateClient(handler);

        var result = await client.CreateAsync(SampleCreate, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(SampleProgram);
    }

    [Fact]
    public async Task UpdateAsync_On204_ReturnsSuccess()
    {
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.NoContent);
        var client = CreateClient(handler);

        var result = await client.UpdateAsync(SampleProgram.Id, SampleUpdate, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        handler.LastRequest!.Method.Should().Be(HttpMethod.Put);
    }

    [Fact]
    public async Task PublishAsync_On204_ReturnsSuccess()
    {
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.NoContent);
        var client = CreateClient(handler);

        var result = await client.PublishAsync(SampleProgram.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        handler.LastRequest!.RequestUri!.AbsolutePath
            .Should().Be($"/api/event-programs/{SampleProgram.Id}/publish");
    }

    [Fact]
    public async Task CancelAsync_On204_ReturnsSuccess()
    {
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.NoContent);
        var client = CreateClient(handler);

        var result = await client.CancelAsync(SampleProgram.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        handler.LastRequest!.RequestUri!.AbsolutePath
            .Should().Be($"/api/event-programs/{SampleProgram.Id}/cancel");
    }

    [Fact]
    public async Task DeleteAsync_On204_ReturnsSuccess()
    {
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.NoContent);
        var client = CreateClient(handler);

        var result = await client.DeleteAsync(SampleProgram.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        handler.LastRequest!.Method.Should().Be(HttpMethod.Delete);
    }

    [Fact]
    public async Task CreateAsync_On400_ReturnsValidationFailureKeyedByDtoProperty()
    {
        const string body = """
            {
              "type": "https://example/validation-error",
              "title": "One or more validation errors occurred",
              "status": 400,
              "errors": {
                "Title": ["Title must not be blank."],
                "EndsAt": ["End date must be strictly after the start date."]
              }
            }
            """;
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.BadRequest, body);
        var client = CreateClient(handler);

        var result = await client.CreateAsync(SampleCreate, CancellationToken.None);

        result.IsValidationFailure.Should().BeTrue();
        result.Errors.Should().ContainKey("Title")
            .WhoseValue.Should().ContainSingle("Title must not be blank.");
        result.Errors.Should().ContainKey("EndsAt");
    }

    [Fact]
    public async Task GetByIdAsync_On404_ReturnsNotFound()
    {
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.NotFound);
        var client = CreateClient(handler);

        var result = await client.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        result.IsNotFound.Should().BeTrue();
        result.Value.Should().BeNull();
    }

    [Fact]
    public async Task PublishAsync_On409_ReturnsConflictCarryingProblemDetail()
    {
        const string body = """
            {
              "type": "https://example/conflict",
              "title": "Conflict",
              "status": 409,
              "detail": "A cancelled program cannot be published."
            }
            """;
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.Conflict, body);
        var client = CreateClient(handler);

        var result = await client.PublishAsync(SampleProgram.Id, CancellationToken.None);

        result.IsConflict.Should().BeTrue();
        result.Message.Should().Be("A cancelled program cannot be published.");
    }

    [Fact]
    public async Task PublishAsync_On403_ReturnsForbidden()
    {
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.Forbidden);
        var client = CreateClient(handler);

        var result = await client.PublishAsync(SampleProgram.Id, CancellationToken.None);

        result.IsForbidden.Should().BeTrue();
    }

    [Fact]
    public async Task SearchAsync_On500_ReturnsUnavailable()
    {
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.InternalServerError);
        var client = CreateClient(handler);

        var result = await client.SearchAsync(new CatalogueQuery(), CancellationToken.None);

        result.IsUnavailable.Should().BeTrue();
    }

    [Fact]
    public async Task GetByIdAsync_OnTimeout_ReturnsUnavailable()
    {
        // A timeout surfaces as TaskCanceledException while the caller's token is NOT
        // cancelled — the client must classify it, not rethrow it.
        var handler = StubHttpMessageHandler.Throwing(
            new TaskCanceledException("The request timed out.", new TimeoutException()));
        var client = CreateClient(handler);

        var result = await client.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        result.IsUnavailable.Should().BeTrue();
    }

    [Fact]
    public async Task SearchAsync_OnConnectionRefused_ReturnsUnavailable()
    {
        var handler = StubHttpMessageHandler.Throwing(
            new HttpRequestException("Connection refused."));
        var client = CreateClient(handler);

        var result = await client.SearchAsync(new CatalogueQuery(), CancellationToken.None);

        result.IsUnavailable.Should().BeTrue();
    }

    [Fact]
    public async Task SearchAsync_OnMalformedSuccessBody_ReturnsUnavailable()
    {
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.OK, "not json at all");
        var client = CreateClient(handler);

        var result = await client.SearchAsync(new CatalogueQuery(), CancellationToken.None);

        result.IsUnavailable.Should().BeTrue();
    }

    [Fact]
    public async Task GetByIdAsync_OnCallerCancellation_Propagates()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var handler = StubHttpMessageHandler.Throwing(
            new TaskCanceledException("Aborted.", null, cancellation.Token));
        var client = CreateClient(handler);

        var act = () => client.GetByIdAsync(Guid.NewGuid(), cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>(
            "caller-initiated aborts must propagate (client contract guarantee 3)");
    }
}
