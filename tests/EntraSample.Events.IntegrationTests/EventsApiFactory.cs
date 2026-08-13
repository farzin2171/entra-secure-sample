using System.Net.Http.Headers;
using Autofac;
using EntraSample.Events.IntegrationTests.Support;
using EntraSample.Events.Services.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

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

        // research.md R6: the "Test" scheme stands in for Microsoft.Identity.Web's JWT bearer
        // scheme, so every test authenticates without a real Entra ID token.
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
        });

        // AllowAllAuthorizationContext stays the resolved IEventProgramAuthorizationContext for
        // any test that doesn't supply role claims — Autofac (not the MS-DI container above) owns
        // this registration, so overriding it needs the container-level test hook.
        builder.ConfigureTestContainer<ContainerBuilder>(container =>
            container.RegisterType<AllowAllAuthorizationContext>()
                .As<IEventProgramAuthorizationContext>()
                .InstancePerLifetimeScope());
    }

    /// <summary>All four permissions — the default caller every Phase 1/2 test predates and expects.</summary>
    private static readonly string AllPermissions = string.Join(',',
        "EventPrograms.Read", "EventPrograms.Write", "EventPrograms.Publish", "EventPrograms.Cancel");

    /// <inheritdoc />
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);

        // Every Phase 1/2 test predates FallbackPolicy and [RequiredScopeOrAppPermission], and
        // calls with no credential or role at all; give clients from this factory a default fake,
        // fully-permissioned token so those tests keep exercising an unrestricted caller unchanged
        // (matching the Phase 1 AllowAllAuthorizationContext behavior they were written against).
        // A test that needs the true-anonymous case (User Story 2) clears the Authorization
        // header; one that needs a narrower grant (User Story 3) overwrites the roles header.
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName, "authenticated");
        client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, AllPermissions);
    }
}
