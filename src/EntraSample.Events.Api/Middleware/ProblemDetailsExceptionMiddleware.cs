using EntraSample.Events.Domain.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace EntraSample.Events.Api.Middleware;

/// <summary>
/// Api layer: maps every exception escaping the pipeline to an RFC 7807 problem document —
/// the single consistent error shape required by FR-017 and Constitution Article VII.
/// Controllers stay free of try/catch noise; unhandled exceptions leak no detail.
/// </summary>
public sealed class ProblemDetailsExceptionMiddleware
{
    /// <summary>
    /// The base URI of every ProblemDetails <c>type</c> the API emits. Shared with the
    /// automatic model-state response so validation failures caught at binding time and
    /// failures thrown from the domain carry the same <c>type</c> (FR-017).
    /// </summary>
    public const string ProblemTypeBase = "https://entrasample.dev/problems/";

    private readonly RequestDelegate _next;
    private readonly ILogger<ProblemDetailsExceptionMiddleware> _logger;

    /// <summary>Creates the middleware.</summary>
    /// <param name="next">The next delegate in the request pipeline.</param>
    /// <param name="logger">Logs unhandled exceptions.</param>
    public ProblemDetailsExceptionMiddleware(
        RequestDelegate next,
        ILogger<ProblemDetailsExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    /// <summary>Invokes the pipeline and converts any escaping exception to a problem document.</summary>
    /// <param name="context">The current HTTP context.</param>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            await WriteProblemAsync(context, exception);
        }
    }

    private async Task WriteProblemAsync(HttpContext context, Exception exception)
    {
        var problem = exception switch
        {
            ValidationException validation => CreateValidationProblem(
                "validation-error",
                "One or more fields are invalid.",
                validation.Errors
                    .GroupBy(failure => failure.PropertyName)
                    .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).ToArray())),

            DomainException domain => CreateValidationProblem(
                "validation-error",
                domain.Message,
                domain.Errors.ToDictionary(pair => pair.Key, pair => pair.Value)),

            NotFoundException notFound => CreateProblem(
                StatusCodes.Status404NotFound, "not-found", "Resource not found", notFound.Message),

            ConflictException conflict => CreateProblem(
                StatusCodes.Status409Conflict, "state-conflict", "State conflict", conflict.Message),

            ForbiddenException forbidden => CreateProblem(
                StatusCodes.Status403Forbidden, "forbidden", "Forbidden", forbidden.Message),

            _ => CreateProblem(
                StatusCodes.Status500InternalServerError,
                "internal-error",
                "An unexpected error occurred",
                detail: null),
        };

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception for {Method} {Path}",
                context.Request.Method, context.Request.Path);
        }

        context.Response.StatusCode = problem.Status!.Value;
        await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
    }

    private static ProblemDetails CreateProblem(int status, string typeSlug, string title, string? detail) => new()
    {
        Status = status,
        Type = ProblemTypeBase + typeSlug,
        Title = title,
        Detail = detail,
    };

    private static ValidationProblemDetails CreateValidationProblem(
        string typeSlug,
        string detail,
        IDictionary<string, string[]> errors) => new(errors)
    {
        Status = StatusCodes.Status400BadRequest,
        Type = ProblemTypeBase + typeSlug,
        Title = "One or more validation errors occurred",
        Detail = detail,
    };
}
