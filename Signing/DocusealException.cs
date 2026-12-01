namespace EsignatureDemo.Signing;

public class DocusealException(string message, Exception? innerException = null, int? statusCode = null, string? body = null)
    : Exception(message, innerException)
{
    public int? StatusCode { get; } = statusCode;
    public string? Body { get; } = body;

    // DocuSeal has no error code for this case, so the 422 response is recognised by its text.
    public bool IsMissingFields =>
        StatusCode == StatusCodes.Status422UnprocessableEntity && Body?.Contains("does not contain fields", StringComparison.Ordinal) == true;
}