using EntraSample.Events.Api.Middleware;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;

namespace EntraSample.Events.Api.Security;

/// <summary>
/// Api layer: decorates the default <see cref="IAuthorizationMiddlewareResultHandler"/> so
/// authentication (401) and authorization (403) failures carry the same Problem Details shape
/// as every other error (Constitution Article VII, research.md R4). Delegates to the default
/// handler first — preserving its behavior (challenge/forbid response headers, and invoking the
/// next delegate on success) — then, only when that produced a bare 401 or 403, writes a
/// matching <see cref="ProblemDetails"/> body.
/// </summary>
public sealed class ProblemDetailsAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

    /// <inheritdoc />
    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);

        if (context.Response.HasStarted)
        {
            return;
        }

        var problem = context.Response.StatusCode switch
        {
            StatusCodes.Status401Unauthorized => CreateProblem(
                StatusCodes.Status401Unauthorized,
                "unauthorized",
                "Unauthorized",
                "A valid bearer token is required to call this endpoint."),

            StatusCodes.Status403Forbidden => CreateProblem(
                StatusCodes.Status403Forbidden,
                "forbidden",
                "Forbidden",
                "The caller does not hold a required permission for this action."),

            _ => null,
        };

        if (problem is not null)
        {
            await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
        }
    }

    private static ProblemDetails CreateProblem(int status, string typeSlug, string title, string detail) => new()
    {
        Status = status,
        Type = ProblemDetailsExceptionMiddleware.ProblemTypeBase + typeSlug,
        Title = title,
        Detail = detail,
    };
}
