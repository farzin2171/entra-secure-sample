using System.ComponentModel.DataAnnotations;

namespace EntraSample.Events.Web.Authentication;

/// <summary>
/// Web layer: the non-secret shape of the <c>AzureAd</c> configuration section, bound with
/// <c>ValidateOnStart</c> so a missing or malformed key fails at startup, naming the key, rather
/// than on the first request (FR-020). The client secret is deliberately not a property here —
/// it lives only in <c>dotnet user-secrets</c> or an environment variable, never a committed
/// file (FR-019), and <c>Microsoft.Identity.Web</c> reads it directly from configuration.
/// </summary>
public sealed class AzureAdOptions
{
    /// <summary>The configuration section this type binds to.</summary>
    public const string SectionName = "AzureAd";

    /// <summary>The Entra ID cloud instance, e.g. <c>https://login.microsoftonline.com/</c>.</summary>
    [Required]
    public string Instance { get; set; } = "";

    /// <summary>The tenant this application signs users in against.</summary>
    [Required]
    public string TenantId { get; set; } = "";

    /// <summary>The Web application's own app registration id.</summary>
    [Required]
    public string ClientId { get; set; } = "";

    /// <summary>The relative path Entra ID redirects back to after sign-in.</summary>
    [Required]
    public string CallbackPath { get; set; } = "";

    /// <summary>The relative path Entra ID redirects back to after sign-out.</summary>
    [Required]
    public string SignedOutCallbackPath { get; set; } = "";
}
