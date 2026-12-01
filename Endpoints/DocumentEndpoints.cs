using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

using EsignatureDemo.Contracts;
using EsignatureDemo.Data;
using EsignatureDemo.Infrastructure;
using EsignatureDemo.Models;
using EsignatureDemo.Signing;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Endpoints;

public static class DocumentEndpoints
{
    public static void MapDocumentEndpoints(this IEndpointRouteBuilder routes)
    {
        var documents = routes.MapGroup("/documents").RequireAuthorization();

        documents.MapGet("/", ListDocuments);
        documents.MapPost("/", CreateDocument);
        documents.MapPost("/upload", UploadDocument).AcceptsUploads();
        documents.MapGet("/{id:int:min(1)}", GetDocument);
        documents.MapPost("/{id:int:min(1)}/send", SendDocument);
        documents.MapPost("/{id:int:min(1)}/archive", ArchiveDocument);
        documents.MapGet("/{id:int:min(1)}/download", DownloadDocument);
        documents.MapGet("/{id:int:min(1)}/audit-log", DownloadAuditLog);
    }

    private static IQueryable<Document> WithDetails(this IQueryable<Document> documents) => documents
        .Include(document => document.Template)
        .Include(document => document.Attendee!.Event)
        .Include(document => document.Submission!.Submitters);

    private static Task<Document?> FindDocumentAsync(
        IQueryable<Document> documents,
        ClaimsPrincipal user,
        int id,
        CancellationToken cancellationToken) =>
        documents.OwnedBy(user).WithDetails().FirstOrDefaultAsync(document => document.Id == id, cancellationToken);

    private static Task<Submission> InviteSignersAsync(
        DocusealService docuseal,
        Template template,
        InvitationRequest invitation,
        CancellationToken cancellationToken)
    {
        var signers = invitation.Signers!
            .Select(signer => new Signer(signer.Name!.Trim(), signer.Email.NullIfBlank()?.ToLowerInvariant(), signer.Role.NullIfBlank()))
            .ToList();

        return docuseal.CreateSubmissionAsync(
            template,
            signers,
            invitation.SendEmail,
            invitation.Message?.Subject.NullIfBlank(),
            invitation.Message?.Body.NullIfBlank(),
            cancellationToken);
    }

    private static async Task<Ok<PagedResponse<DocumentResponse, DocumentCounts>>> ListDocuments(
        string? tab,
        ClaimsPrincipal user,
        AppDbContext db,
        CancellationToken cancellationToken,
        [Range(1, Pagination.MaxPage)] int page = 1)
    {
        var documents = db.Documents.OwnedBy(user);
        var active = documents.Where(document => document.ArchivedAt == null);
        var filtered = tab switch
        {
            "registrations" => active.Where(document => document.AttendeeId != null),
            "one-off" => active.Where(document => document.AttendeeId == null),
            "archived" => documents.Where(document => document.ArchivedAt != null),
            _ => active,
        };
        var (rows, hasNextPage) = await filtered
            .AsNoTracking()
            .WithDetails()
            .OrderByDescending(document => document.CreatedAt)
            .ThenByDescending(document => document.Id)
            .ToPageAsync(page, cancellationToken);
        var counts = new DocumentCounts(
            await active.CountAsync(cancellationToken),
            await active.CountAsync(document => document.AttendeeId != null, cancellationToken),
            await active.CountAsync(document => document.AttendeeId == null, cancellationToken),
            await documents.CountAsync(document => document.ArchivedAt != null, cancellationToken));

        return TypedResults.Ok(new PagedResponse<DocumentResponse, DocumentCounts>(
            [.. rows.Select(document => DocumentResponse.From(document))],
            page,
            hasNextPage,
            counts));
    }

    private static async Task<Results<Created<DocumentResponse>, UnprocessableEntity<ApiError>>> CreateDocument(
        DocumentRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        CancellationToken cancellationToken)
    {
        var template = await db.Templates
            .OwnedBy(user)
            .FirstOrDefaultAsync(template => template.Id == request.TemplateId && template.ArchivedAt == null, cancellationToken);

        if (template is null)
        {
            return ApiResults.Invalid(Messages.OwnTemplate, "templateId");
        }

        Submission submission;

        try
        {
            submission = await InviteSignersAsync(docuseal, template, request, cancellationToken);
        }
        catch (DocusealException exception) when (exception.IsMissingFields)
        {
            return ApiResults.Invalid(Messages.MissingFields);
        }

        var document = new Document { AccountId = template.AccountId, Template = template, Submission = submission };

        db.Documents.Add(document);

        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            await docuseal.DiscardSubmissionAsync(submission);

            throw;
        }

        return TypedResults.Created($"/api/documents/{document.Id}", DocumentResponse.From(document));
    }

    private static async Task<Results<Created<DocumentResponse>, UnprocessableEntity<ApiError>>> UploadDocument(
        IFormFileCollection files,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        CancellationToken cancellationToken)
    {
        var pdfs = files.GetFiles("files");

        if (Uploads.Validate(pdfs) is { } error)
        {
            return ApiResults.Invalid(error, "files");
        }

        var accountId = user.GetAccountId();
        var template = await docuseal.CreateTemplateAsync(accountId, user.GetAccountName(), pdfs, name: null, reusable: false, cancellationToken);
        var document = new Document { AccountId = accountId, Template = template };

        db.Documents.Add(document);

        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            await docuseal.DiscardTemplateAsync(template);

            throw;
        }

        return TypedResults.Created($"/api/documents/{document.Id}", DocumentResponse.From(document));
    }

    private static async Task<Results<Ok<DocumentDetailResponse>, NotFound>> GetDocument(
        int id,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        CancellationToken cancellationToken)
    {
        var document = await FindDocumentAsync(db.Documents.AsNoTracking(), user, id, cancellationToken);

        if (document is null)
        {
            return TypedResults.NotFound();
        }

        var isDraft = document.Submission is null && document.ArchivedAt is null;
        var roles = isDraft ? await docuseal.GetTemplateRolesAsync(document.Template, cancellationToken) : null;
        var response = DocumentResponse.From(document, roles);
        var firstSigner = document.Submission?.Submitters.MinBy(submitter => submitter.Id);

        return TypedResults.Ok(new DocumentDetailResponse(
            response.Id,
            response.Status,
            response.Template,
            response.Event,
            response.Signers,
            response.CompletedAt,
            response.ArchivedAt,
            response.CreatedAt,
            isDraft ? docuseal.BuilderToken(user.GetAccountEmail(), document.Template) : null,
            firstSigner is null ? null : docuseal.DocumentPreviewToken(firstSigner)));
    }

    private static async Task<Results<Ok<DocumentResponse>, NotFound, UnprocessableEntity<ApiError>>> SendDocument(
        int id,
        InvitationRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        CancellationToken cancellationToken)
    {
        var document = await FindDocumentAsync(db.Documents.AsNoTracking(), user, id, cancellationToken);

        if (document is null || document.Submission is not null || document.ArchivedAt is not null)
        {
            return TypedResults.NotFound();
        }

        Submission submission;

        try
        {
            submission = await InviteSignersAsync(docuseal, document.Template, request, cancellationToken);
        }
        catch (DocusealException exception) when (exception.IsMissingFields)
        {
            return ApiResults.Invalid(Messages.MissingFields);
        }

        bool claimed;

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken.None);

            db.Submissions.Add(submission);
            await db.SaveChangesAsync(CancellationToken.None);

            // Only a document that is still a draft takes the submission, so one of two overlapping sends wins.
            claimed = await db.Documents
                .Where(draft => draft.Id == document.Id && draft.SubmissionId == null && draft.ArchivedAt == null)
                .ExecuteUpdateAsync(draft => draft.SetProperty(d => d.SubmissionId, submission.Id), CancellationToken.None) == 1;

            // Without the commit the transaction is rolled back when it is disposed.
            if (claimed)
            {
                await transaction.CommitAsync(CancellationToken.None);
            }
        }
        catch
        {
            await docuseal.DiscardSubmissionAsync(submission);

            throw;
        }

        if (!claimed)
        {
            await docuseal.DiscardSubmissionAsync(submission);

            return TypedResults.NotFound();
        }

        document.SubmissionId = submission.Id;
        document.Submission = submission;

        return TypedResults.Ok(DocumentResponse.From(document));
    }

    private static async Task<Results<Ok<DocumentResponse>, NotFound>> ArchiveDocument(
        int id,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var document = await FindDocumentAsync(db.Documents, user, id, cancellationToken);

        if (document is null)
        {
            return TypedResults.NotFound();
        }

        if (document.ArchivedAt is null)
        {
            if (document.Submission is not null)
            {
                await docuseal.ArchiveSubmissionAsync(document.Submission, cancellationToken);
            }

            // Only a document that is not archived yet gets the time, so archiving it again changes nothing.
            await db.Documents
                .Where(row => row.Id == document.Id && row.ArchivedAt == null)
                .ExecuteUpdateAsync(row => row.SetProperty(d => d.ArchivedAt, time.UtcNow()), CancellationToken.None);
            await db.Entry(document).ReloadAsync(cancellationToken);
        }

        return TypedResults.Ok(DocumentResponse.From(document));
    }

    private static async Task<Results<FileStreamHttpResult, NotFound>> DownloadDocument(
        int id,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        CancellationToken cancellationToken)
    {
        var document = await FindDocumentAsync(db.Documents.AsNoTracking(), user, id, cancellationToken);
        var file = document?.Submission is null ? null : await docuseal.GetSignedDocumentAsync(document.Submission, cancellationToken);

        return file is null ? TypedResults.NotFound() : TypedResults.Stream(file.Content, file.ContentType, file.FileName);
    }

    private static async Task<Results<FileStreamHttpResult, NotFound>> DownloadAuditLog(
        int id,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        CancellationToken cancellationToken)
    {
        var document = await FindDocumentAsync(db.Documents.AsNoTracking(), user, id, cancellationToken);
        var file = document?.Submission is null ? null : await docuseal.GetAuditLogAsync(document.Submission, cancellationToken);

        return file is null ? TypedResults.NotFound() : TypedResults.Stream(file.Content, file.ContentType, file.FileName);
    }
}