using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using EsignatureDemo.Infrastructure;
using EsignatureDemo.Models;

using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EsignatureDemo.Signing;

public record Signer(string Name, string? Email = null, string? Role = null)
{
    public Dictionary<string, object?>? Values { get; init; }
    public Dictionary<string, object?>? Metadata { get; init; }
}

public record RemoteFile(Stream Content, string ContentType, string FileName);

public partial class DocusealService(
    HttpClient httpClient,
    IOptions<DocusealOptions> options,
    TimeProvider time,
    ILogger<DocusealService> logger)
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(5);
    private static readonly TimeSpan WebhookTolerance = TimeSpan.FromMinutes(5);
    private static readonly JsonWebTokenHandler TokenHandler = new() { SetDefaultTimesOnTokenCreation = false };

    private readonly DocusealOptions _options = options.Value;

    private readonly Docuseal.DocusealClient _client = new(
        options.Value.ApiKey,
        new Docuseal.ClientOptions { BaseUrl = options.Value.ApiUrl, HttpClient = httpClient });

    public string BuilderToken(string accountEmail, Template template) => SignToken(new()
    {
        ["user_email"] = _options.UserEmail,
        ["integration_email"] = accountEmail,
        ["template_id"] = template.DocusealId,
    });

    public string DocumentPreviewToken(Submitter submitter) => SignToken(new()
    {
        ["slug"] = submitter.Slug,
        ["preview"] = true,
    });

    public string TemplatePreviewToken(Template template, string role) => SignToken(new()
    {
        ["slug"] = template.Slug,
        ["role"] = role,
        ["dry_run"] = true,
    });

    // Each secret that is configured must match; with none configured every request is accepted.
    public bool IsValidWebhook(IHeaderDictionary headers, byte[] body)
    {
        if (_options.WebhookSecret != "" && !FixedTimeEquals(headers["X-Webhook-Secret"].ToString(), _options.WebhookSecret))
        {
            return false;
        }

        if (_options.WebhookHmacSecret == "")
        {
            return true;
        }

        var parts = headers["X-Docuseal-Signature"].ToString().Split('.', 2);

        if (parts.Length != 2 || parts[0].Length == 0 || !parts[0].All(char.IsAsciiDigit) || !long.TryParse(parts[0], out var timestamp))
        {
            return false;
        }

        if (Math.Abs(time.GetUtcNow().ToUnixTimeSeconds() - timestamp) > WebhookTolerance.TotalSeconds)
        {
            return false;
        }

        byte[] payload = [.. Encoding.UTF8.GetBytes($"{parts[0]}."), .. body];
        var expected = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(_options.WebhookHmacSecret), payload));

        return FixedTimeEquals(parts[1], expected);
    }

    public async Task<Template> CreateTemplateAsync(
        int accountId,
        string folderName,
        IReadOnlyList<IFormFile> files,
        string? name,
        bool reusable,
        CancellationToken cancellationToken)
    {
        var templateName = string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(files[0].FileName) : name.Trim();
        var externalId = Guid.NewGuid().ToString();
        var documents = new List<Docuseal.CreateTemplateFromPdfDocumentParams>();

        // The API takes each file as a base64 string.
        foreach (var file in files)
        {
            var bytes = new byte[file.Length];

            await using var stream = file.OpenReadStream();
            await stream.ReadExactlyAsync(bytes, cancellationToken);

            documents.Add(new() { Name = file.FileName, File = Convert.ToBase64String(bytes) });
        }

        var template = await RequestAsync(
            async () => await _client.CreateTemplateFromPdfAsync(
                new Docuseal.CreateTemplateFromPdfParams
                {
                    Name = templateName,
                    FolderName = folderName,
                    ExternalId = externalId,
                    SharedLink = false,
                    Documents = documents,
                },
                cancellationToken: cancellationToken),
            cancellationToken);

        return new Template
        {
            AccountId = accountId,
            Name = templateName,
            Reusable = reusable,
            ExternalId = externalId,
            DocusealId = template.Id,
            Slug = template.Slug,
            Roles = [.. template.Submitters.Select(submitter => submitter.Name)],
        };
    }

    public async Task<List<string>> GetTemplateRolesAsync(Template template, CancellationToken cancellationToken)
    {
        if (template.Roles.Count > 0)
        {
            return template.Roles;
        }

        var remote = await RequestAsync(
            async () => await _client.GetTemplateAsync(template.DocusealId, cancellationToken: cancellationToken),
            cancellationToken);

        return [.. remote.Submitters.Select(submitter => submitter.Name)];
    }

    public Task ArchiveTemplateAsync(Template template, CancellationToken cancellationToken) =>
        RequestAsync(async () => await _client.ArchiveTemplateAsync(template.DocusealId, cancellationToken: cancellationToken), cancellationToken);

    public async Task<Submission> CreateSubmissionAsync(
        Template template,
        IReadOnlyList<Signer> signers,
        bool sendEmail,
        string? subject,
        string? body,
        CancellationToken cancellationToken)
    {
        var submitters = signers.Select(signer => (Signer: signer, ExternalId: Guid.NewGuid().ToString())).ToList();

        var remote = await RequestAsync(
            async () => await _client.CreateSubmissionAsync(
                new Docuseal.CreateSubmissionParams
                {
                    TemplateId = template.DocusealId,
                    SendEmail = sendEmail,
                    Message = subject is null && body is null ? null : new Docuseal.CreateSubmissionMessageParams { Subject = subject, Body = body },
                    ExpireAt = time.UtcNow().AddMonths(1).ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
                    Submitters = [.. submitters.Select(submitter => new Docuseal.CreateSubmissionSubmitterParams
                    {
                        Name = submitter.Signer.Name,
                        Email = submitter.Signer.Email,
                        Role = submitter.Signer.Role,
                        ExternalId = submitter.ExternalId,
                        Values = submitter.Signer.Values,
                        Metadata = submitter.Signer.Metadata,
                    })],
                },
                cancellationToken: cancellationToken),
            cancellationToken);

        var submission = new Submission { AccountId = template.AccountId, TemplateId = template.Id, DocusealId = remote.Id };

        foreach (var (signer, externalId) in submitters)
        {
            var created = remote.Submitters.First(submitter => submitter.ExternalId == externalId);

            submission.Submitters.Add(new Submitter
            {
                Name = signer.Name,
                Email = signer.Email,
                Role = signer.Role,
                ExternalId = externalId,
                DocusealId = created.Id,
                Slug = created.Slug,
            });
        }

        return submission;
    }

    public Task ArchiveSubmissionAsync(Submission submission, CancellationToken cancellationToken) =>
        RequestAsync(async () => await _client.ArchiveSubmissionAsync(submission.DocusealId, cancellationToken: cancellationToken), cancellationToken);

    // What DocuSeal has just created is saved locally even when the client has gone away, and it is archived again
    // when it cannot be saved (a lost race, a failed write), so that nothing stays in DocuSeal without a local record.
    public async Task DiscardSubmissionAsync(Submission submission)
    {
        try
        {
            await ArchiveSubmissionAsync(submission, CancellationToken.None);
        }
        catch (DocusealException)
        {
            // Already logged; the response of the request does not depend on this cleanup.
        }
    }

    public async Task DiscardTemplateAsync(Template template)
    {
        try
        {
            await ArchiveTemplateAsync(template, CancellationToken.None);
        }
        catch (DocusealException)
        {
            // Already logged; the response of the request does not depend on this cleanup.
        }
    }

    public async Task<RemoteFile?> GetSignedDocumentAsync(Submission submission, CancellationToken cancellationToken)
    {
        var result = await RequestAsync(
            async () => await _client.GetSubmissionDocumentsAsync(
                submission.DocusealId,
                new Docuseal.GetSubmissionDocumentsParams { Merge = true },
                cancellationToken: cancellationToken),
            cancellationToken);

        return await DownloadAsync(result.Documents.FirstOrDefault()?.Url, cancellationToken);
    }

    public async Task<RemoteFile?> GetAuditLogAsync(Submission submission, CancellationToken cancellationToken)
    {
        var remote = await RequestAsync(
            async () => await _client.GetSubmissionAsync(submission.DocusealId, cancellationToken: cancellationToken),
            cancellationToken);

        return await DownloadAsync(remote.AuditLogUrl, cancellationToken);
    }

    private async Task<RemoteFile?> DownloadAsync(string? url, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(url))
        {
            return null;
        }

        // The signed document and the audit log are both PDF files.
        var content = await RequestAsync(async () => await httpClient.GetStreamAsync(url, cancellationToken), cancellationToken);
        var fileName = Uri.UnescapeDataString(Path.GetFileName(new Uri(url).AbsolutePath));

        return new RemoteFile(content, "application/pdf", fileName == "" ? "document.pdf" : fileName);
    }

    private string SignToken(Dictionary<string, object> claims)
    {
        if (!_options.IsConfigured)
        {
            throw new DocusealException("DocuSeal is not configured");
        }

        return TokenHandler.CreateToken(new SecurityTokenDescriptor
        {
            Claims = claims,
            Expires = time.UtcNow().Add(TokenLifetime),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.ApiKey)),
                SecurityAlgorithms.HmacSha256),
        });
    }

    private static bool FixedTimeEquals(string left, string right) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(left), Encoding.UTF8.GetBytes(right));

    // The SDK reports API errors with its own exception; network failures and timeouts surface as HttpClient ones. A
    // request the caller gave up on is not a DocuSeal failure and is left to propagate.
    private async Task<T> RequestAsync<T>(Func<Task<T>> request, CancellationToken cancellationToken)
    {
        try
        {
            return await request();
        }
        catch (Exception exception) when (exception is Docuseal.DocusealClientException or HttpRequestException or JsonException
            || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            var api = exception as Docuseal.DocusealClientApiException;
            var body = api?.Body?.ToString();
            var failure = new DocusealException(body is null ? exception.Message : $"{exception.Message} {body}", exception, api?.StatusCode, body);

            if (!failure.IsMissingFields)
            {
                LogRequestFailed(failure);
            }

            throw failure;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "DocuSeal request failed")]
    private partial void LogRequestFailed(Exception exception);
}