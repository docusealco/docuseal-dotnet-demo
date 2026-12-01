using EsignatureDemo.Contracts;

using Microsoft.AspNetCore.Mvc;

namespace EsignatureDemo.Infrastructure;

public static class Uploads
{
    public const int MaxFiles = 10;
    public const long MaxFileSize = 50 * 1024 * 1024;
    public const long MaxRequestSize = MaxFiles * MaxFileSize + 1024 * 1024;

    public static string? Validate(IReadOnlyList<IFormFile> files)
    {
        if (files.Count == 0)
        {
            return Messages.NoFiles;
        }

        if (files.Count > MaxFiles)
        {
            return Messages.TooManyFiles;
        }

        if (files.Any(file => file.ContentType != "application/pdf"))
        {
            return Messages.PdfOnly;
        }

        return files.Any(file => file.Length > MaxFileSize) ? Messages.FileTooLarge : null;
    }

    // The form limit applies to each file. It is the size of the whole request rather than MaxFileSize, so that a file
    // over the limit is read and answered by Validate with a message instead of failing the request while it is parsed.
    public static RouteHandlerBuilder AcceptsUploads(this RouteHandlerBuilder builder) => builder
        .WithFormOptions(multipartBodyLengthLimit: MaxRequestSize)
        .WithMetadata(new RequestSizeLimitAttribute(MaxRequestSize));
}