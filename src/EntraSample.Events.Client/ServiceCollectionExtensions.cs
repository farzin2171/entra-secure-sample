using EntraSample.Events.Client.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EntraSample.Events.Client;

/// <summary>
/// Client layer: owns the typed-client pipeline for the Event Programs API (research R4). The
/// registration is the contract: base address from configuration only (FR-118),
/// <see cref="ApiTokenHandler"/> in the pipeline as the Phase 3 seam, and the standard
/// resilience handler bounding every call to roughly five seconds so an unreachable API becomes
/// a prompt service-unavailable page rather than a hung request (research R5).
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>The configuration key holding the API's absolute base address.</summary>
    public const string BaseUrlKey = "EventsApi:BaseUrl";

    /// <summary>The configuration key holding the delegated scopes requested for a signed-in user.</summary>
    public const string ScopesKey = "EventProgramsApi:Scopes";

    /// <summary>The configuration key holding the app-only scope requested for an anonymous visitor.</summary>
    public const string AppOnlyScopeKey = "EventProgramsApi:AppOnlyScope";

    /// <summary>
    /// Registers <see cref="IEventProgramApiClient"/> as a typed client. Fails at startup —
    /// not first request — when the base address is missing or not an absolute URI (FR-118).
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="configuration">Configuration carrying <c>EventsApi:BaseUrl</c>.</param>
    public static IServiceCollection AddEventProgramApiClient(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var baseUrl = configuration[BaseUrlKey];
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException(
                $"Configuration value '{BaseUrlKey}' is missing. Set it to the Event Programs API's " +
                "base address (e.g. https://localhost:7001) in appsettings — the address is never " +
                "compiled in (FR-118).");
        }

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseAddress))
        {
            throw new InvalidOperationException(
                $"Configuration value '{BaseUrlKey}' ('{baseUrl}') is not an absolute URI. Use a full " +
                "address such as https://localhost:7001 (FR-118).");
        }

        var delegatedScopes = configuration.GetSection(ScopesKey).Get<string[]>();
        if (delegatedScopes is null or [])
        {
            throw new InvalidOperationException(
                $"Configuration value '{ScopesKey}' is missing or empty. Set it to the delegated scopes " +
                "requested for the Event Programs API on behalf of a signed-in user (FR-019).");
        }

        var appOnlyScope = configuration[AppOnlyScopeKey];
        if (string.IsNullOrWhiteSpace(appOnlyScope))
        {
            throw new InvalidOperationException(
                $"Configuration value '{AppOnlyScopeKey}' is missing. Set it to the API's client-credentials " +
                "'.default' scope, used so an anonymous visitor can still read the catalogue (FR-019).");
        }

        services.AddHttpContextAccessor();
        services.AddTransient<ApiTokenHandler>(serviceProvider => new ApiTokenHandler(
            serviceProvider.GetRequiredService<IHttpContextAccessor>(),
            delegatedScopes,
            appOnlyScope));

        services.AddHttpClient<IEventProgramApiClient, EventProgramApiClient>(client =>
            {
                client.BaseAddress = baseAddress;
            })
            .AddHttpMessageHandler<ApiTokenHandler>()
            .AddStandardResilienceHandler(options =>
            {
                // One knob bounds the whole call: ~5s total so the ServiceUnavailable page
                // appears promptly when the API is down (research R5). Attempt timeout and
                // sampling window are set to satisfy the handler's option constraints.
                options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(5);
                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
                options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(4);
            });

        return services;
    }
}
