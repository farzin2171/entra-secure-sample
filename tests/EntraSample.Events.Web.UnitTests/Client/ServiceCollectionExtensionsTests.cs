using EntraSample.Events.Client;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EntraSample.Events.Web.UnitTests.Client;

/// <summary>
/// FR-118: the API's address comes from configuration and a bad configuration fails at
/// startup — inside <c>AddEventProgramApiClient</c> — with a message naming the key, never at
/// first request. Phase 3b (FR-019) extends this to the delegated scopes and the app-only
/// scope <c>ApiTokenHandler</c> requests.
/// </summary>
public class ServiceCollectionExtensionsTests
{
    private static readonly string[] DefaultScopes = ["api://test-api/EventPrograms.Read"];
    private const string DefaultAppOnlyScope = "api://test-api/.default";

    private static IConfiguration BuildConfiguration(
        string? baseUrl,
        string[]? scopes = null,
        string? appOnlyScope = null)
    {
        var values = new Dictionary<string, string?>();
        if (baseUrl is not null)
        {
            values[ServiceCollectionExtensions.BaseUrlKey] = baseUrl;
        }

        scopes ??= DefaultScopes;
        for (var i = 0; i < scopes.Length; i++)
        {
            values[$"{ServiceCollectionExtensions.ScopesKey}:{i}"] = scopes[i];
        }

        if (appOnlyScope is not null)
        {
            values[ServiceCollectionExtensions.AppOnlyScopeKey] = appOnlyScope;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [Fact]
    public void AddEventProgramApiClient_MissingBaseUrl_FailsAtStartupNamingTheKey()
    {
        var services = new ServiceCollection();

        var act = () => services.AddEventProgramApiClient(
            BuildConfiguration(null, appOnlyScope: DefaultAppOnlyScope));

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{ServiceCollectionExtensions.BaseUrlKey}*missing*");
    }

    [Fact]
    public void AddEventProgramApiClient_RelativeBaseUrl_FailsAtStartupNamingTheValue()
    {
        var services = new ServiceCollection();

        var act = () => services.AddEventProgramApiClient(
            BuildConfiguration("/not-absolute", appOnlyScope: DefaultAppOnlyScope));

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*not an absolute URI*");
    }

    [Fact]
    public void AddEventProgramApiClient_MissingScopes_FailsAtStartupNamingTheKey()
    {
        var services = new ServiceCollection();

        var act = () => services.AddEventProgramApiClient(
            BuildConfiguration("https://localhost:7001", scopes: [], appOnlyScope: DefaultAppOnlyScope));

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{ServiceCollectionExtensions.ScopesKey}*missing*");
    }

    [Fact]
    public void AddEventProgramApiClient_MissingAppOnlyScope_FailsAtStartupNamingTheKey()
    {
        var services = new ServiceCollection();

        var act = () => services.AddEventProgramApiClient(
            BuildConfiguration("https://localhost:7001", appOnlyScope: null));

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{ServiceCollectionExtensions.AppOnlyScopeKey}*missing*");
    }

    [Fact]
    public void AddEventProgramApiClient_ValidConfiguration_RegistersResolvableTypedClient()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddEventProgramApiClient(
            BuildConfiguration("https://localhost:7001", appOnlyScope: DefaultAppOnlyScope));
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IEventProgramApiClient>()
            .Should().BeOfType<EventProgramApiClient>();
    }
}
