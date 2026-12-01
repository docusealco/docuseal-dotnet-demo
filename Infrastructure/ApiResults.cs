using EsignatureDemo.Contracts;

using Microsoft.AspNetCore.Http.HttpResults;

namespace EsignatureDemo.Infrastructure;

public static class ApiResults
{
    public static UnprocessableEntity<ApiError> Invalid(string message, string? field = null) => TypedResults.UnprocessableEntity(
        new ApiError(message, field is null ? null : new Dictionary<string, string[]> { [field] = [message] }));

    public static JsonHttpResult<ApiError> BadGateway(string message) =>
        TypedResults.Json(new ApiError(message), statusCode: StatusCodes.Status502BadGateway);
}