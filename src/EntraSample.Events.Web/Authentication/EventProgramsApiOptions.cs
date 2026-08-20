using System.ComponentModel.DataAnnotations;

namespace EntraSample.Events.Web.Authentication;

/// <summary>
/// Web layer: the scopes this application requests for the Event Programs API, bound with
/// <c>ValidateOnStart</c> (FR-020). <see cref="Scopes"/> are the delegated permissions requested
/// for a signed-in user (<c>ApiTokenHandler</c>, <c>ClaimsUserPermissions</c>); <see cref="AppOnlyScope"/>
/// is the client-credentials <c>.default</c> scope the Web application's own service principal
/// uses so an anonymous visitor can still read the catalogue from the now fully-secured API
/// (research.md addendum — the Web app's service principal must be assigned the
/// <c>EventPrograms.Read</c> app role for this to succeed against a real tenant).
/// </summary>
public sealed class EventProgramsApiOptions
{
    /// <summary>The configuration section this type binds to.</summary>
    public const string SectionName = "EventProgramsApi";

    /// <summary>The delegated scopes requested for the signed-in user.</summary>
    [Required]
    [MinLength(1)]
    public string[] Scopes { get; set; } = [];

    /// <summary>
    /// The client-credentials scope (e.g. <c>api://&lt;api-app-id&gt;/.default</c>) used to read
    /// the catalogue on behalf of an anonymous visitor.
    /// </summary>
    [Required]
    public string AppOnlyScope { get; set; } = "";
}
