using System.Net;
using System.Text;

namespace EntraSample.Events.Web.UnitTests.Client;

/// <summary>
/// A scripted <see cref="HttpMessageHandler"/> so client tests never open a socket: either
/// answers with the configured status and body, or throws the configured exception — the two
/// ways a real API interaction can go.
/// </summary>
public sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly HttpStatusCode _statusCode;
    private readonly string? _body;
    private readonly Exception? _exception;

    /// <summary>Records the last request for URI/method assertions.</summary>
    public HttpRequestMessage? LastRequest { get; private set; }

    private StubHttpMessageHandler(HttpStatusCode statusCode, string? body, Exception? exception)
    {
        _statusCode = statusCode;
        _body = body;
        _exception = exception;
    }

    /// <summary>Answers every request with the given status and optional JSON body.</summary>
    public static StubHttpMessageHandler Responding(HttpStatusCode statusCode, string? body = null) =>
        new(statusCode, body, null);

    /// <summary>Throws the given exception for every request, as a failing transport would.</summary>
    public static StubHttpMessageHandler Throwing(Exception exception) =>
        new(default, null, exception);

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        LastRequest = request;

        if (_exception is not null)
        {
            throw _exception;
        }

        var response = new HttpResponseMessage(_statusCode);
        if (_body is not null)
        {
            response.Content = new StringContent(_body, Encoding.UTF8, "application/json");
        }

        return Task.FromResult(response);
    }
}
