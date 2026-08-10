using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Http.Resilience;

namespace EntraSample.Events.Web.UnitTests.Infrastructure;

/// <summary>
/// Hosts the web application in-process with the typed client's primary handler replaced by a
/// per-test script, so web tests exercise the full stack — routing, controller, ApiResult
/// switch, Razor views — without the API process ever running (research R10). Set
/// <see cref="Script"/> before issuing a request; the default answers 500 so a test that
/// forgets fails loudly as a ServiceUnavailable page, never a hung socket.
/// </summary>
public sealed class WebAppFixture : WebApplicationFactory<Program>
{
    /// <summary>The scripted API: examine the request, return the response.</summary>
    public Func<HttpRequestMessage, HttpResponseMessage> Script { get; set; } =
        _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

    /// <summary>Every request the web app sent to the (scripted) API, in order.</summary>
    public List<HttpRequestMessage> ApiRequests { get; } = [];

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
        });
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
