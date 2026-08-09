using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EntraSample.Events.IntegrationTests;

/// <summary>
/// Hosts the real API in-process for integration tests. Each factory instance points the Data
/// layer at a uniquely named InMemory database, so test classes never share state — one
/// factory per test class gives full isolation.
/// </summary>
public class EventsApiFactory : WebApplicationFactory<Program>
{
    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Events:DatabaseName", $"EventsTests-{Guid.NewGuid():N}");
    }
}
