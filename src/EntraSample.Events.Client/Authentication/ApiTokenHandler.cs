namespace EntraSample.Events.Client.Authentication;

/// <summary>
/// Client layer: the Phase 3 token-acquisition attachment point (Constitution Article VIII).
/// In Phase 2 this handler forwards every request untouched. In Phase 3 it acquires a token
/// for the Event Programs API (on-behalf-of flow) and sets the <c>Authorization</c> header —
/// changing only this class's body, never its registration in the typed-client pipeline and
/// never the controllers or <see cref="IEventProgramApiClient"/> callers.
/// </summary>
public sealed class ApiTokenHandler : DelegatingHandler
{
    /// <summary>Forwards the request unchanged. Phase 3 sets the Authorization header here.</summary>
    /// <param name="request">The outgoing API request.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        return base.SendAsync(request, cancellationToken);
    }
}
