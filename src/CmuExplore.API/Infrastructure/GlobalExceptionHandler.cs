using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CmuExplore.API.Infrastructure;

/// <summary>
/// Turns application exceptions into RFC 7807 problem details responses. Anything it doesn't recognise falls through
/// to the default handler, which answers 500 problem details without exception details.
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails? problem = exception switch
        {
            ValidationException ex => new ValidationProblemDetails(ToErrors(ex))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
            },
            UnauthorizedException ex => Problem(StatusCodes.Status401Unauthorized, "Unauthorized.", ex.Message),
            ForbiddenException ex => Problem(StatusCodes.Status403Forbidden, "Forbidden.", ex.Message),
            NotFoundException ex => Problem(StatusCodes.Status404NotFound, "Resource not found.", ex.Message),
            ConflictException ex => Problem(StatusCodes.Status409Conflict, "Conflict.", ex.Message),
            DomainException ex => Problem(StatusCodes.Status422UnprocessableEntity, "Business rule violated.", ex.Message),
            // A concurrent request beat the service's own check (e.g. the same id or email created twice).
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                Problem(StatusCodes.Status409Conflict, "Conflict.", "A record with the same unique value already exists."),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } =>
                Problem(StatusCodes.Status409Conflict, "Conflict.", "The record refers to, or is referred to by, a record that doesn't exist or changed."),
            DbUpdateConcurrencyException => Problem(StatusCodes.Status409Conflict, "Concurrency conflict.",
                "The record was changed by another request. Reload it and try again."),
            _ => null,
        };

        if (problem is null)
            return false; // Fall through to the default 500 handler.

        logger.LogInformation("Request failed with {Status}: {Message}", problem.Status, exception.Message);
        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static Dictionary<string, string[]> ToErrors(ValidationException ex) =>
        ex.Errors
            .GroupBy(e => CamelCasePath(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

    // "Comments[0].Text" -> "comments[0].text", to match the JSON property names clients send.
    private static string CamelCasePath(string path) =>
        string.Join('.', path.Split('.').Select(p => p.Length == 0 ? p : char.ToLowerInvariant(p[0]) + p[1..]));

    private static ProblemDetails Problem(int status, string title, string detail) =>
        new() { Status = status, Title = title, Detail = detail };
}
