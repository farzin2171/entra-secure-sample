using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Identity.Web;

namespace EntraSample.Events.Web.UnitTests.Infrastructure;

/// <summary>
/// Hosts the web application in-process with the typed client's primary handler replaced by a
/// per-test script, so web tests exercise the full stack — routing, controller, ApiResult
/// switch, Razor views — without the API process ever running (research R10). Set
/// <see cref="Script"/> before issuing a request; the default answers 500 so a test that
/// forgets fails loudly as a ServiceUnavailable page, never a hung socket.
///
/// Phase 3b (research.md R5): <see cref="TestAuthenticationHandler"/> replaces
/// <c>Microsoft.Identity.Web</c>'s OpenID Connect scheme as the default, and
/// <see cref="TokenAcquisition"/> (a <see cref="StubTokenAcquisition"/>) replaces
/// <c>ITokenAcquisition</c> — no test in this suite contacts a real tenant. Every client this
/// fixture creates is signed in with all four <c>EventPrograms.*</c> roles by default, so the
/// Phase 1/2 tests written before sign-in existed (<c>IndexTests</c>, <c>CreateTests</c>,
/// <c>EditTests</c>, <c>LifecycleTests</c>) keep passing unmodified (FR-024); a test exercising
/// the anonymous or a narrower-permission path clears or replaces those default headers.
/// </summary>
public sealed class WebAppFixture : WebApplicationFactory<Program>
{
    /// <summary>The scripted API: examine the request, return the response.</summary>
    public Func<HttpRequestMessage, HttpResponseMessage> Script { get; set; } =
        _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

    /// <summary>Every request the web app sent to the (scripted) API, in order.</summary>
    public List<HttpRequestMessage> ApiRequests { get; } = [];

    /// <summary>The stubbed token acquisition every request in this fixture resolves.</summary>
    public StubTokenAcquisition TokenAcquisition { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(configuration =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EventsApi:BaseUrl"] = "https://api.stub",
            }));

        builder.ConfigureServices(services =>
        {
            // Swap the transport under every named client for the script.
            services.ConfigureAll<HttpClientFactoryOptions>(options =>
                options.HttpMessageHandlerBuilderActions.Add(handlerBuilder =>
                    handlerBuilder.PrimaryHandler = new ScriptedHandler(this)));

            // The resilience pipeline stays in the loop, but retries against an in-memory
            // stub must not spend real backoff time.
            services.ConfigureAll<HttpStandardResilienceOptions>(options =>
            {
                options.Retry.MaxRetryAttempts = 1;
                options.Retry.Delay = TimeSpan.FromMilliseconds(1);
            });

            // Registered last, so it is the one DefaultScheme/DefaultChallengeScheme resolve to,
            // overriding Program.cs's own AddAuthentication(OpenIdConnectDefaults...) call.
            services.AddAuthentication(TestAuthenticationHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                    TestAuthenticationHandler.SchemeName, _ => { });

            // Registered last, so it is the one resolved wherever ITokenAcquisition is injected,
            // overriding Program.cs's own EnableTokenAcquisitionToCallDownstreamApi registration.
            services.AddSingleton<ITokenAcquisition>(TokenAcquisition);
        });
    }

    /// <inheritdoc />
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);

        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.SignedInHeader, "true");
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.GivenNameHeader, "Ada");
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.FamilyNameHeader, "Lovelace");
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.PreferredUsernameHeader, "ada.lovelace@example.com");
    }

    /// <summary>A client with no signed-in session at all — the anonymous visitor (User Story 1).</summary>
    public HttpClient CreateAnonymousClient(WebApplicationFactoryClientOptions? options = null)
    {
        var client = options is null ? CreateClient() : CreateClient(options);
        client.DefaultRequestHeaders.Remove(TestAuthenticationHandler.SignedInHeader);
        client.DefaultRequestHeaders.Remove(TestAuthenticationHandler.GivenNameHeader);
        client.DefaultRequestHeaders.Remove(TestAuthenticationHandler.FamilyNameHeader);
        client.DefaultRequestHeaders.Remove(TestAuthenticationHandler.PreferredUsernameHeader);

        return client;
    }

    /// <summary>
    /// A signed-in client carrying exactly the given identity claims (User Story 2) — unset
    /// claims are absent, not defaulted, so a test can exercise <c>Initials()</c>'s fallback
    /// ladder precisely.
    /// </summary>
    public HttpClient CreateSignedInClient(
        string? givenName = null,
        string? familyName = null,
        string? displayName = null,
        string? preferredUsername = null,
        WebApplicationFactoryClientOptions? options = null)
    {
        var client = options is null ? CreateClient() : CreateClient(options);
        void Set(string header, string? value)
        {
            client.DefaultRequestHeaders.Remove(header);
            if (value is not null)
            {
                client.DefaultRequestHeaders.Add(header, value);
            }
        }

        client.DefaultRequestHeaders.Remove(TestAuthenticationHandler.SignedInHeader);
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.SignedInHeader, "true");
        Set(TestAuthenticationHandler.GivenNameHeader, givenName);
        Set(TestAuthenticationHandler.FamilyNameHeader, familyName);
        Set(TestAuthenticationHandler.DisplayNameHeader, displayName);
        Set(TestAuthenticationHandler.PreferredUsernameHeader, preferredUsername);

        return client;
    }

    private sealed class ScriptedHandler : HttpMessageHandler
    {
        private readonly WebAppFixture _fixture;

        public ScriptedHandler(WebAppFixture fixture)
        {
            _fixture = fixture;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            _fixture.ApiRequests.Add(request);
            return Task.FromResult(_fixture.Script(request));
        }
    }
}
