using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace EntraSample.Events.Web.Infrastructure;

/// <summary>
/// Web layer: one-shot flash messages across the POST-redirect-GET boundary (FR-114). A flash
/// travels in <c>TempData</c>, renders once through <c>_Alerts.cshtml</c>, then is gone. Only
/// success and warning text travels this channel — error detail never does (FR-116); errors
/// render as pages or <c>ModelState</c> entries.
/// </summary>
public static class FlashExtensions
{
    /// <summary>The TempData key <c>_Alerts.cshtml</c> reads for the success flash.</summary>
    public const string SuccessKey = "Flash.Success";

    /// <summary>The TempData key <c>_Alerts.cshtml</c> reads for the warning flash.</summary>
    public const string WarningKey = "Flash.Warning";

    /// <summary>Attaches a one-shot success message to the page this result lands on.</summary>
    /// <param name="result">The result to decorate, typically a redirect.</param>
    /// <param name="message">The confirmation shown to the coordinator.</param>
    public static IActionResult WithSuccess(this IActionResult result, string message) =>
        new FlashResult(result, SuccessKey, message);

    /// <summary>Attaches a one-shot warning message to the page this result lands on.</summary>
    /// <param name="result">The result to decorate, typically a redirect.</param>
    /// <param name="message">The plain-language warning shown to the coordinator.</param>
    public static IActionResult WithWarning(this IActionResult result, string message) =>
        new FlashResult(result, WarningKey, message);

    /// <summary>
    /// Wraps an inner result and writes the flash into TempData at execution time, when the
    /// HttpContext — and therefore the TempData dictionary — is available.
    /// </summary>
    private sealed class FlashResult : IActionResult
    {
        private readonly IActionResult _inner;
        private readonly string _key;
        private readonly string _message;

        public FlashResult(IActionResult inner, string key, string message)
        {
            _inner = inner;
            _key = key;
            _message = message;
        }

        public Task ExecuteResultAsync(ActionContext context)
        {
            var factory = context.HttpContext.RequestServices
                .GetRequiredService<ITempDataDictionaryFactory>();
            factory.GetTempData(context.HttpContext)[_key] = _message;

            return _inner.ExecuteResultAsync(context);
        }
    }
}
