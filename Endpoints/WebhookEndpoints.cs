using System.Text.Json;
using System.Text.Json.Serialization;

using EsignatureDemo.Contracts;
using EsignatureDemo.Data;
using EsignatureDemo.Infrastructure;
using EsignatureDemo.Signing;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Endpoints;

public static class WebhookEndpoints
{
    private const long MaxBodySize = 1024 * 1024;

    private static readonly JsonSerializerOptions PayloadOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public static void MapWebhookEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/webhooks/docuseal", Receive).WithMetadata(new RequestSizeLimitAttribute(MaxBodySize));
    }

    private sealed record WebhookEvent(string? EventType, WebhookData? Data);

    private sealed record WebhookData(
        int? Id,
        string? ExternalId,
        DateTimeOffset? OpenedAt,
        DateTimeOffset? StartedAt,
        DateTimeOffset? DeclinedAt,
        DateTimeOffset? CompletedAt,
        DateTimeOffset? ExpireAt,
        List<WebhookSubmitter>? Submitters);

    private sealed record WebhookSubmitter(string? ExternalId);

    // The signature covers the exact bytes DocuSeal sent, so the body is read raw instead of being bound from JSON.
    private static async Task<Results<Ok, JsonHttpResult<ApiError>, BadRequest>> Receive(
        HttpRequest request,
        AppDbContext db,
        DocusealService docuseal,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer, cancellationToken);

        var body = buffer.ToArray();

        if (!docuseal.IsValidWebhook(request.Headers, body))
        {
            return TypedResults.Json(new ApiError(Messages.Webhook), statusCode: StatusCodes.Status401Unauthorized);
        }

        WebhookEvent? webhook;

        try
        {
            webhook = JsonSerializer.Deserialize<WebhookEvent>(body, PayloadOptions);
        }
        catch (JsonException)
        {
            return TypedResults.BadRequest();
        }

        switch (webhook)
        {
            case { EventType: "form.viewed" or "form.started" or "form.declined" or "form.completed", Data: { Id: { } docusealId, ExternalId: { } externalId } data }:
                await RecordSubmitterEventAsync(db, time, webhook.EventType, data, docusealId, externalId, cancellationToken);
                break;
            case { EventType: "submission.expired", Data: { Id: { } docusealId, Submitters: { } submitters } data }:
                await ExpireSubmissionAsync(db, time, data, docusealId, submitters, cancellationToken);
                break;
        }

        return TypedResults.Ok();
    }

    private static async Task RecordSubmitterEventAsync(
        AppDbContext db,
        TimeProvider time,
        string eventType,
        WebhookData data,
        int docusealId,
        string externalId,
        CancellationToken cancellationToken)
    {
        var submissionId = await db.Submitters
            .Where(submitter => submitter.ExternalId == externalId && submitter.DocusealId == docusealId)
            .Select(submitter => (int?)submitter.SubmissionId)
            .FirstOrDefaultAsync(cancellationToken);

        if (submissionId is null)
        {
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Two signers can complete at the same moment. Locking the submission makes the second webhook wait and then
        // read the first one's result, so one of them sees every signer completed.
        var submission = await db.Submissions
            .FromSql($"SELECT * FROM submissions WHERE id = {submissionId} FOR UPDATE")
            .SingleAsync(cancellationToken);
        var submitters = await db.Submitters.Where(submitter => submitter.SubmissionId == submission.Id).ToListAsync(cancellationToken);
        var submitter = submitters.Single(submitter => submitter.ExternalId == externalId);
        var now = time.UtcNow();

        switch (eventType)
        {
            case "form.viewed":
                submitter.OpenedAt ??= data.OpenedAt?.UtcDateTime ?? now;
                break;
            case "form.started":
                submitter.StartedAt ??= data.StartedAt?.UtcDateTime ?? now;
                break;
            case "form.declined":
                submitter.DeclinedAt ??= data.DeclinedAt?.UtcDateTime ?? now;
                break;
            case "form.completed":
                submitter.CompletedAt ??= data.CompletedAt?.UtcDateTime ?? now;
                break;
        }

        if (submitters.All(other => other.CompletedAt is not null))
        {
            submission.CompletedAt ??= submitter.CompletedAt;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ExpireSubmissionAsync(
        AppDbContext db,
        TimeProvider time,
        WebhookData data,
        int docusealId,
        List<WebhookSubmitter> submitters,
        CancellationToken cancellationToken)
    {
        var externalIds = submitters.Select(submitter => submitter?.ExternalId).OfType<string>().ToList();
        var submission = await db.Submissions.FirstOrDefaultAsync(
            submission => submission.DocusealId == docusealId
                && submission.Submitters.Any(submitter => externalIds.Contains(submitter.ExternalId)),
            cancellationToken);

        if (submission is null)
        {
            return;
        }

        submission.ExpiredAt ??= data.ExpireAt?.UtcDateTime ?? time.UtcNow();
        await db.SaveChangesAsync(cancellationToken);
    }
}