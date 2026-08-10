using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace EntraSample.Events.Web.Infrastructure;

/// <summary>
/// Web layer: 303 See Other redirects for POST outcomes (contracts/web-routes.md, research R7).
/// A 303 tells the browser to GET the landing page, which is exactly the POST-redirect-GET
/// contract — the framework's built-in redirects only offer 302.
/// </summary>
public static class RedirectExtensions
{
    /// <summary>Redirects to an action with 303 See Other — the PRG-correct status for a POST outcome.</summary>
    /// <param name="controller">The executing controller.</param>
    /// <param name="actionName">The action to land on with a GET.</param>
    /// <param name="routeValues">Route values for the landing action, if any.</param>
    public static IActionResult SeeOther(
        this Controller controller,
        string actionName,
        object? routeValues = null)
    {
        return new SeeOtherResult(actionName, routeValues);
    }

    /// <summary>Resolves the action's address at execution time and answers 303 + Location.</summary>
    private sealed class SeeOtherResult : IActionResult
    {
        private readonly string _actionName;
        private readonly object? _routeValues;

        public SeeOtherResult(string actionName, object? routeValues)
        {
            _actionName = actionName;
            _routeValues = routeValues;
        }

        public Task ExecuteResultAsync(ActionContext context)
        {
            var urlHelper = context.HttpContext.RequestServices
                .GetRequiredService<IUrlHelperFactory>()
                .GetUrlHelper(context);
            var location = urlHelper.Action(_actionName, _routeValues)
                ?? throw new InvalidOperationException(
                    $"No route resolves action '{_actionName}' for a redirect.");

            context.HttpContext.Response.StatusCode = StatusCodes.Status303SeeOther;
            context.HttpContext.Response.Headers.Location = location;
            return Task.CompletedTask;
        }
    }
}
