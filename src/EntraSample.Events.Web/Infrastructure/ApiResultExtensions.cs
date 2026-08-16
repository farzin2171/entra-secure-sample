using EntraSample.Events.Client;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EntraSample.Events.Web.Infrastructure;

/// <summary>
/// Web layer: the one translation from an <see cref="ApiResult"/> to an <see cref="IActionResult"/>
/// (plan, Design Highlights). Every action delegates its outcome switch here so no arm is ever
/// forgotten: the caller supplies what is action-specific (success, form redisplay, conflict
/// landing), and the shared arms — not-found, forbidden, unavailable — render the same pages
/// everywhere (FR-115, FR-116).
/// </summary>
public static class ApiResultExtensions
{
    /// <summary>
    /// Copies the API's field-keyed validation messages into <paramref name="modelState"/> so the
    /// standard tag helpers render them against the offending fields (FR-112). Keys are DTO
    /// property names, which the form view model matches by construction.
    /// </summary>
    /// <param name="result">A result whose <see cref="ApiResult.IsValidationFailure"/> is true.</param>
    /// <param name="modelState">The model state of the form being redisplayed.</param>
    public static void CopyValidationErrorsTo(this ApiResult result, ModelStateDictionary modelState)
    {
        foreach (var (field, messages) in result.Errors)
        {
            foreach (var message in messages)
            {
                modelState.AddModelError(field, message);
            }
        }
    }

    /// <summary>
    /// Translates the result into the page the coordinator sees, per the switch in plan.md.
    /// Outcomes a flow cannot produce need no handler; anything unhandled degrades to the
    /// service-unavailable page rather than leaking detail (FR-116).
    /// </summary>
    /// <param name="result">The API call's outcome.</param>
    /// <param name="controller">The executing controller, for its views, response, and model state.</param>
    /// <param name="onSuccess">The action-specific success result (redirect + flash, or a view).</param>
    /// <param name="onValidationFailure">Redisplays the form; the errors are already in ModelState when this runs.</param>
    /// <param name="onConflict">The action-specific conflict landing, given the API's plain-language message (FR-113).</param>
    /// <param name="onNotFound">Overrides the not-found page where absence is benign — deleting what is already gone is done, not an error.</param>
    /// <param name="onForbidden">
    /// Redisplays the current page with a "not permitted" message and the submitted input intact
    /// (FR-317, contracts/forbidden-handling.md). Omitted by read actions the API cannot forbid
    /// for an authenticated caller; write actions supply it. Without one, the existing 403 +
    /// <c>AccessDenied</c> default applies unchanged.
    /// </param>
    public static IActionResult ToActionResult(
        this ApiResult result,
        Controller controller,
        Func<IActionResult> onSuccess,
        Func<IActionResult>? onValidationFailure = null,
        Func<string, IActionResult>? onConflict = null,
        Func<IActionResult>? onNotFound = null,
        Func<IActionResult>? onForbidden = null)
    {
        if (result.IsSuccess)
        {
            return onSuccess();
        }

        if (result.IsValidationFailure && onValidationFailure is not null)
        {
            result.CopyValidationErrorsTo(controller.ModelState);
            return onValidationFailure();
        }

        if (result.IsNotFound)
        {
            if (onNotFound is not null)
            {
                return onNotFound();
            }

            controller.Response.StatusCode = StatusCodes.Status404NotFound;
            return controller.View("NotFound");
        }

        if (result.IsConflict && onConflict is not null)
        {
            return onConflict(result.Message!);
        }

        if (result.IsForbidden)
        {
            controller.Response.StatusCode = StatusCodes.Status403Forbidden;
            return onForbidden is not null ? onForbidden() : controller.View("AccessDenied");
        }

        controller.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return controller.View("ServiceUnavailable");
    }
}
