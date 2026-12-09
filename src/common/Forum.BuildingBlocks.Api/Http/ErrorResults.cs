using FunctionalPrimitives.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Forum.BuildingBlocks.Api.Http;

public static class ErrorResults
{
    /// <summary>
    /// A failed result as an RFC 7807 problem response. The first error's kind sets the status; every
    /// error's message is in the detail and in "errors".
    /// </summary>
    public static ProblemHttpResult ToProblem(this IReadOnlyList<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        var status = (errors.Count > 0 ? errors[0] : null) switch
        {
            ValidationError => StatusCodes.Status400BadRequest,
            UnauthorizedError => StatusCodes.Status401Unauthorized,
            ForbiddenError => StatusCodes.Status403Forbidden,
            NotFoundError => StatusCodes.Status404NotFound,
            ConflictError or InvalidStateError => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError,
        };

        return TypedResults.Problem(
            statusCode: status,
            detail: string.Join(" ", errors.Select(e => e.Message)),
            extensions: new Dictionary<string, object?>
            {
                ["errors"] = errors.Select(e => new { code = e.Code, message = e.Message }).ToArray(),
            }
        );
    }
}
