using System.Text.Json;

using EsignatureDemo.Contracts;

using Microsoft.AspNetCore.WebUtilities;

namespace EsignatureDemo.Infrastructure;

// Writes every framework-generated problem (validation, 401, 404, 400, 500...) in the error shape of openapi.yaml
// instead of RFC 9457 problem details.
public class ApiErrorWriter : IProblemDetailsWriter
{
    public bool CanWrite(ProblemDetailsContext context) => context.HttpContext.Request.Path.StartsWithSegments("/api");

    public ValueTask WriteAsync(ProblemDetailsContext context)
    {
        var response = context.HttpContext.Response;

        if (context.ProblemDetails is HttpValidationProblemDetails { Errors.Count: > 0 } validation)
        {
            var errors = validation.Errors.ToDictionary(
                error => JsonNamingPolicy.CamelCase.ConvertName(error.Key),
                error => error.Value.Distinct().ToArray());

            response.StatusCode = StatusCodes.Status422UnprocessableEntity;

            return new ValueTask(response.WriteAsJsonAsync(new ApiError(errors.Values.First()[0], errors)));
        }

        var message = response.StatusCode switch
        {
            StatusCodes.Status400BadRequest => "The request could not be read.",
            StatusCodes.Status401Unauthorized => "Please sign in.",
            >= 500 => "Something went wrong. Please try again.",
            _ => ReasonPhrases.GetReasonPhrase(response.StatusCode),
        };

        return new ValueTask(response.WriteAsJsonAsync(new ApiError(message)));
    }
}