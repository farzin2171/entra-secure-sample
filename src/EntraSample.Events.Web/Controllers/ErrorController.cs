using Microsoft.AspNetCore.Mvc;

namespace EntraSample.Events.Web.Controllers;

/// <summary>
/// Web layer: renders the shared error surfaces (FR-115, FR-116). The exception handler
/// re-executes into <see cref="Unhandled"/> and the status-code pages middleware into
/// <see cref="ByStatusCode(int)"/>, so every failure becomes an actionable page — never a stack
/// trace, raw payload, or blank response. Re-execution keeps the original request's method, so
/// the routes are verb-agnostic and exempt from anti-forgery — a rejected POST (a stale token,
/// FR-117) must still land on a page rather than a 405.
/// </summary>
[Route("error")]
[IgnoreAntiforgeryToken]
public class ErrorController : Controller
{
    /// <summary>An unhandled exception in the web application itself. Detail is logged, not shown.</summary>
    [Route("")]
    public IActionResult Unhandled()
    {
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View("Error");
    }

    /// <summary>A non-success status code re-executed into its matching page.</summary>
    /// <param name="statusCode">The original response's status code.</param>
    [Route("{statusCode:int}")]
    public IActionResult ByStatusCode(int statusCode)
    {
        return statusCode switch
        {
            StatusCodes.Status404NotFound => View("NotFound"),
            StatusCodes.Status503ServiceUnavailable => View("ServiceUnavailable"),
            _ => View("Error"),
        };
    }
}
