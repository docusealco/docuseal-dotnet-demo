using EsignatureDemo.Contracts;
using EsignatureDemo.Signing;

using Microsoft.AspNetCore.Diagnostics;

namespace EsignatureDemo.Infrastructure;

public class ApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is DocusealException)
        {
            httpContext.Response.StatusCode = StatusCodes.Status502BadGateway;
            await httpContext.Response.WriteAsJsonAsync(new ApiError(Messages.Service), cancellationToken);

            return true;
        }

        // A request that cannot be bound gets the same answer without this branch, but is then logged as an unhandled
        // error although the client caused it.
        if (exception is BadHttpRequestException badRequest)
        {
            httpContext.Response.StatusCode = badRequest.StatusCode;

            return await httpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
                .TryWriteAsync(new() { HttpContext = httpContext, Exception = exception });
        }

        return false;
    }
}