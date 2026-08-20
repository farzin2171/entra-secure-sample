using System.Security.Claims;

namespace EntraSample.Events.Web.Authentication;

/// <summary>
/// Web layer: the one place identity claims are read for display (FR-015, research.md R6) —
/// views and view models must not index into <see cref="ClaimsPrincipal.Claims"/> directly.
/// Reads the ID token's claims only (given/family name, display name, preferred username); the
/// authorization-adjacent <c>roles</c> claim lives on the API access token instead and is read
/// separately by <c>ClaimsUserPermissions</c> (research.md R1).
/// </summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Two uppercase initials from given/family name claims where present (FR-011); otherwise
    /// derived from the display name — two initials for a multi-word name, one for a single
    /// word — and never empty for a signed-in user (FR-012).
    /// </summary>
    /// <param name="principal">The signed-in user.</param>
    public static string Initials(this ClaimsPrincipal principal)
    {
        var givenName = principal.FindFirst(ClaimTypes.GivenName)?.Value ?? principal.FindFirst("given_name")?.Value;
        var familyName = principal.FindFirst(ClaimTypes.Surname)?.Value ?? principal.FindFirst("family_name")?.Value;

        if (!string.IsNullOrWhiteSpace(givenName) && !string.IsNullOrWhiteSpace(familyName))
        {
            return $"{givenName.Trim()[0]}{familyName.Trim()[0]}".ToUpperInvariant();
        }

        var words = principal.DisplayName()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return words.Length switch
        {
            0 => "?", // never blank, even with no usable claim at all (FR-012 edge case)
            1 => words[0][0].ToString().ToUpperInvariant(),
            _ => $"{words[0][0]}{words[^1][0]}".ToUpperInvariant(),
        };
    }

    /// <summary>The display name shown in the identity control's hover/open state (FR-013).</summary>
    /// <param name="principal">The signed-in user.</param>
    public static string DisplayName(this ClaimsPrincipal principal) =>
        principal.FindFirst("name")?.Value
        ?? principal.Identity?.Name
        ?? "";

    /// <summary>The account name (organizational username) shown alongside the display name (FR-013).</summary>
    /// <param name="principal">The signed-in user.</param>
    public static string AccountName(this ClaimsPrincipal principal) =>
        principal.FindFirst("preferred_username")?.Value
        ?? principal.FindFirst(ClaimTypes.Upn)?.Value
        ?? principal.DisplayName();
}
