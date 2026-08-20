using System.Security.Claims;

namespace EntraSample.Events.Web.Models;

/// <summary>
/// Web layer: everything the "My tokens" demo page renders — the signed-in session's ID token
/// claims and the delegated access token acquired for the Event Programs API, raw and decoded.
/// A teaching aid only (mirrors what quickstart.md already points readers at jwt.ms for);
/// never render raw bearer tokens like this in a production application.
/// </summary>
public sealed class TokenInfoViewModel
{
    /// <summary>The claims already present on the signed-in session (from the ID token).</summary>
    public required IReadOnlyList<Claim> IdTokenClaims { get; init; }

    /// <summary>The raw ID token, if the session captured one.</summary>
    public string? IdToken { get; init; }

    /// <summary>The delegated access token's claims, empty when acquisition failed.</summary>
    public IReadOnlyList<Claim> AccessTokenClaims { get; init; } = [];

    /// <summary>The raw delegated access token for the Event Programs API, if acquisition succeeded.</summary>
    public string? AccessToken { get; init; }

    /// <summary>A plain-language explanation when the access token could not be acquired.</summary>
    public string? AccessTokenError { get; init; }
}
