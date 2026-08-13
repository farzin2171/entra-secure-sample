using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EntraSample.Events.IntegrationTests.Support;
using FluentAssertions;

namespace EntraSample.Events.IntegrationTests;

/// <summary>
/// User Stories 1-3 acceptance scenarios (spec): a fully-permissioned caller succeeds on every
/// action through the real four-permission gate (User Story 1); anonymous and wrong-permission
/// callers are rejected (User Stories 2-3, added by later phases in this same file per
/// tasks.md's parallel-tests note).
/// </summary>
public class AuthorizationTests : IClassFixture<EventsApiFactory>
{
    private readonly EventsApiFactory _factory;

    public AuthorizationTests(EventsApiFactory factory)
    {
        _factory = factory;
    }

    private sealed record ProgramResponse(Guid Id, string Status);

    private sealed record ProblemResponse(string Type, string Title, int Status, string? Detail);

    private HttpClient CreateClientWithRoles(params string[] roles)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Remove(TestAuthHandler.RolesHeader);
        client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, string.Join(',', roles));

        return client;
    }

    private static object ValidCreateRequest(string title) => new
    {
        title,
        description = "Exercises every action with a fully-permissioned caller.",
        location = "Toronto HQ, Room 2A",
        capacity = 25,
        startsAt = DateTimeOffset.UtcNow.AddDays(30),
        endsAt = DateTimeOffset.UtcNow.AddDays(30).AddHours(2),
    };

    [Fact]
    public async Task FullyPermissionedCaller_SucceedsOnEveryAction()
    {
        var client = CreateClientWithRoles(
            "EventPrograms.Read", "EventPrograms.Write", "EventPrograms.Publish", "EventPrograms.Cancel");

        var listResponse = await client.GetAsync("/api/event-programs?pageSize=1");
        listResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var createResponse = await client.PostAsJsonAsync(
            "/api/event-programs", ValidCreateRequest("Fully Permissioned Flow"));
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await createResponse.Content.ReadFromJsonAsync<ProgramResponse>())!;

        var getByIdResponse = await client.GetAsync($"/api/event-programs/{created.Id}");
        getByIdResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var updateResponse = await client.PutAsJsonAsync(
            $"/api/event-programs/{created.Id}", ValidCreateRequest("Fully Permissioned Flow (updated)"));
        updateResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var publishResponse = await client.PostAsync($"/api/event-programs/{created.Id}/publish", content: null);
        publishResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var cancelResponse = await client.PostAsync($"/api/event-programs/{created.Id}/cancel", content: null);
        cancelResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var deleteResponse = await client.DeleteAsync($"/api/event-programs/{created.Id}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static async Task AssertUnauthorizedAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        problem!.Type.Should().EndWith("unauthorized", "spec FR-002: no valid token must be distinguishable from a wrong-permission 403");
    }

    [Fact]
    public async Task Anonymous_OnReadAction_Returns401Unauthorized()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        var response = await client.GetAsync("/api/event-programs");

        await AssertUnauthorizedAsync(response);
    }

    [Fact]
    public async Task Anonymous_OnWriteAction_Returns401Unauthorized()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        var response = await client.PostAsJsonAsync("/api/event-programs", ValidCreateRequest("Anonymous Write Attempt"));

        await AssertUnauthorizedAsync(response);
    }

    [Fact]
    public async Task MalformedOrExpiredToken_Returns401UnauthorizedIdenticallyToAnonymous()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestAuthHandler.InvalidTokenMarker);

        var response = await client.GetAsync("/api/event-programs");

        await AssertUnauthorizedAsync(response);
    }

    private static async Task AssertForbiddenAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        problem!.Type.Should().EndWith("forbidden", "spec FR-002: a wrong-permission caller must be distinguishable from the not-authenticated case");
    }

    [Fact]
    public async Task ReadOnlyCaller_SucceedsOnViewActions_AndIsForbiddenOnEveryMutation()
    {
        var admin = CreateClientWithRoles(
            "EventPrograms.Read", "EventPrograms.Write", "EventPrograms.Publish", "EventPrograms.Cancel");
        var createResponse = await admin.PostAsJsonAsync(
            "/api/event-programs", ValidCreateRequest("Read-Only Boundary Target"));
        var existing = (await createResponse.Content.ReadFromJsonAsync<ProgramResponse>())!;

        var readOnly = CreateClientWithRoles("EventPrograms.Read");

        (await readOnly.GetAsync("/api/event-programs?pageSize=1")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await readOnly.GetAsync($"/api/event-programs/{existing.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);

        await AssertForbiddenAsync(await readOnly.PostAsJsonAsync(
            "/api/event-programs", ValidCreateRequest("Should Never Be Created")));
        await AssertForbiddenAsync(await readOnly.PutAsJsonAsync(
            $"/api/event-programs/{existing.Id}", ValidCreateRequest("Should Never Be Renamed")));
        await AssertForbiddenAsync(await readOnly.DeleteAsync($"/api/event-programs/{existing.Id}"));
        await AssertForbiddenAsync(await readOnly.PostAsync($"/api/event-programs/{existing.Id}/publish", content: null));
        await AssertForbiddenAsync(await readOnly.PostAsync($"/api/event-programs/{existing.Id}/cancel", content: null));
    }

    [Fact]
    public async Task WriteAndPublishCaller_SucceedsWithoutCancel_AndIsForbiddenOnCancel()
    {
        var client = CreateClientWithRoles("EventPrograms.Write", "EventPrograms.Publish");

        var createResponse = await client.PostAsJsonAsync(
            "/api/event-programs", ValidCreateRequest("Write Publish Boundary Target"));
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await createResponse.Content.ReadFromJsonAsync<ProgramResponse>())!;

        (await client.PutAsJsonAsync(
            $"/api/event-programs/{created.Id}", ValidCreateRequest("Write Publish Boundary Target (updated)")))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PostAsync($"/api/event-programs/{created.Id}/publish", content: null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        await AssertForbiddenAsync(await client.PostAsync($"/api/event-programs/{created.Id}/cancel", content: null));

        (await client.DeleteAsync($"/api/event-programs/{created.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task CancelOnlyCaller_SucceedsOnCancel_AndIsForbiddenOnCreate()
    {
        var admin = CreateClientWithRoles(
            "EventPrograms.Read", "EventPrograms.Write", "EventPrograms.Publish", "EventPrograms.Cancel");
        var createResponse = await admin.PostAsJsonAsync(
            "/api/event-programs", ValidCreateRequest("Cancel-Only Boundary Target"));
        var existing = (await createResponse.Content.ReadFromJsonAsync<ProgramResponse>())!;

        var cancelOnly = CreateClientWithRoles("EventPrograms.Cancel");

        (await cancelOnly.PostAsync($"/api/event-programs/{existing.Id}/cancel", content: null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        await AssertForbiddenAsync(await cancelOnly.PostAsJsonAsync(
            "/api/event-programs", ValidCreateRequest("Should Never Be Created")));
    }
}
