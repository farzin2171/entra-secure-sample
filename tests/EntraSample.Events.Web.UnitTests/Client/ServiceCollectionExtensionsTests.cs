using EntraSample.Events.Client;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EntraSample.Events.Web.UnitTests.Client;

/// <summary>
/// FR-118: the API's address comes from configuration and a bad configuration fails at
/// startup — inside <c>AddEventProgramApiClient</c> — with a message naming the key, never at
/// first request.
/// </summary>
public class ServiceCollectionExtensionsTests
{
    private static IConfiguration BuildConfiguration(string? baseUrl)
    {
        var values = new Dictionary<string, string?>();
        if (baseUrl is not null)
        {
            values[ServiceCollectionExtensions.BaseUrlKey] = baseUrl;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [Fact]
    public void AddEventProgramApiClient_MissingBaseUrl_FailsAtStartupNamingTheKey()
    {
        var services = new ServiceCollection();

        var act = () => services.AddEventProgramApiClient(BuildConfiguration(null));

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{ServiceCollectionExtensions.BaseUrlKey}*missing*");
    }

    [Fact]
    public void AddEventProgramApiClient_RelativeBaseUrl_FailsAtStartupNamingTheValue()
    {
        var services = new ServiceCollection();

        var act = () => services.AddEventProgramApiClient(BuildConfiguration("/not-absolute"));

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*not an absolute URI*");
    }

    [Fact]
    public void AddEventProgramApiClient_ValidBaseUrl_RegistersResolvableTypedClient()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddEventProgramApiClient(BuildConfiguration("https://localhost:7001"));
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IEventProgramApiClient>()
            .Should().BeOfType<EventProgramApiClient>();
    }
}
