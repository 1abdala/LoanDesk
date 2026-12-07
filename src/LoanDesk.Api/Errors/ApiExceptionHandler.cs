using LoanDesk.Application.Common;
using LoanDesk.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LoanDesk.Api.Errors;

/// <summary>
/// Translates business exceptions into HTTP responses in one place (NFR-06),
/// so controllers and services never deal with status codes:
///   DomainValidationException / RequestValidationException -> 400,
///   NotFoundException -> 404, DomainConflictException / ConcurrencyConflictException -> 409.
/// Anything else falls through to the default handler: 500 without details.
/// </summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails? problem = exception switch
        {
            DomainValidationException e => new ValidationProblemDetails(
                new Dictionary<string, string[]> { ["Application"] = e.Errors.ToArray() })
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "The application does not meet the requirements.",
            },
            RequestValidationException e => new ValidationProblemDetails(
                new Dictionary<string, string[]> { [e.Field] = [e.Message] })
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
            },
            NotFoundException e => new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = e.Message },
            DomainConflictException e => new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = e.Message },
            ConcurrencyConflictException e => new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = e.Message },
            _ => null,
        };

        if (problem is null)
        {
            return false; // not ours: let the default handler return a generic 500
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
