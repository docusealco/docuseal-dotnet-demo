using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

using EsignatureDemo.Contracts;
using EsignatureDemo.Data;
using EsignatureDemo.Infrastructure;
using EsignatureDemo.Models;
using EsignatureDemo.Signing;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Endpoints;

public static class TemplateEndpoints
{
    public static void MapTemplateEndpoints(this IEndpointRouteBuilder routes)
    {
        var templates = routes.MapGroup("/templates").RequireAuthorization();

        templates.MapGet("/", ListTemplates);
        templates.MapPost("/", CreateTemplate).AcceptsUploads();
        templates.MapGet("/{id:int:min(1)}", GetTemplate);
        templates.MapPatch("/{id:int:min(1)}", UpdateTemplate);
        templates.MapGet("/{id:int:min(1)}/preview", GetTemplatePreview);
        templates.MapPost("/{id:int:min(1)}/archive", ArchiveTemplate);
    }

    private static Task<Template?> FindTemplateAsync(
        IQueryable<Template> templates,
        ClaimsPrincipal user,
        int id,
        CancellationToken cancellationToken) =>
        templates.OwnedBy(user).FirstOrDefaultAsync(template => template.Id == id, cancellationToken);

    private static async Task<Ok<PagedResponse<TemplateResponse, ArchiveCounts>>> ListTemplates(
        ClaimsPrincipal user,
        AppDbContext db,
        CancellationToken cancellationToken,
        bool archived = false,
        [Range(1, Pagination.MaxPage)] int page = 1)
    {
        var templates = db.Templates.OwnedBy(user).Where(template => template.Reusable);
        var (rows, hasNextPage) = await templates
            .AsNoTracking()
            .Where(template => template.ArchivedAt != null == archived)
            .OrderByDescending(template => template.CreatedAt)
            .ThenByDescending(template => template.Id)
            .ToPageAsync(page, cancellationToken);
        var counts = new ArchiveCounts(
            await templates.CountAsync(template => template.ArchivedAt == null, cancellationToken),
            await templates.CountAsync(template => template.ArchivedAt != null, cancellationToken));

        return TypedResults.Ok(new PagedResponse<TemplateResponse, ArchiveCounts>(
            [.. rows.Select(template => TemplateResponse.From(template))],
            page,
            hasNextPage,
            counts));
    }

    private static async Task<Results<Created<TemplateResponse>, UnprocessableEntity<ApiError>>> CreateTemplate(
        IFormFileCollection files,
        [FromForm] string? name,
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

        var template = await docuseal.CreateTemplateAsync(user.GetAccountId(), user.GetAccountName(), pdfs, name, reusable: true, cancellationToken);

        db.Templates.Add(template);

        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            await docuseal.DiscardTemplateAsync(template);

            throw;
        }

        return TypedResults.Created($"/api/templates/{template.Id}", TemplateResponse.From(template));
    }

    private static async Task<Results<Ok<TemplateDetailResponse>, NotFound>> GetTemplate(
        int id,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        CancellationToken cancellationToken)
    {
        var template = await FindTemplateAsync(db.Templates.AsNoTracking(), user, id, cancellationToken);

        if (template is null || template.ArchivedAt is not null)
        {
            return TypedResults.NotFound();
        }

        var roles = await docuseal.GetTemplateRolesAsync(template, cancellationToken);

        return TypedResults.Ok(new TemplateDetailResponse(
            template.Id,
            template.Name,
            template.Slug,
            roles,
            template.Reusable,
            template.ArchivedAt,
            template.CreatedAt,
            docuseal.BuilderToken(user.GetAccountEmail(), template)));
    }

    private static async Task<Results<Ok<TemplateResponse>, NotFound>> UpdateTemplate(
        int id,
        TemplateRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var template = await FindTemplateAsync(db.Templates, user, id, cancellationToken);

        if (template is null || template.ArchivedAt is not null)
        {
            return TypedResults.NotFound();
        }

        template.Name = request.Name!.Trim();
        template.Roles = [.. request.Roles!.Where(role => !string.IsNullOrWhiteSpace(role)).Select(role => role!)];
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(TemplateResponse.From(template));
    }

    private static async Task<Results<Ok<TemplatePreviewResponse>, NotFound>> GetTemplatePreview(
        int id,
        string? role,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        CancellationToken cancellationToken)
    {
        var template = await FindTemplateAsync(db.Templates.AsNoTracking(), user, id, cancellationToken);

        if (template is null || template.ArchivedAt is not null)
        {
            return TypedResults.NotFound();
        }

        var roles = await docuseal.GetTemplateRolesAsync(template, cancellationToken);
        var party = roles.Contains(role!) ? role! : roles.FirstOrDefault() ?? "";

        return TypedResults.Ok(new TemplatePreviewResponse(
            TemplateResponse.From(template, roles),
            party,
            docuseal.TemplatePreviewToken(template, party)));
    }

    private static async Task<Results<Ok<TemplateResponse>, NotFound>> ArchiveTemplate(
        int id,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var template = await FindTemplateAsync(db.Templates, user, id, cancellationToken);

        if (template is null)
        {
            return TypedResults.NotFound();
        }

        if (template.ArchivedAt is null)
        {
            await docuseal.ArchiveTemplateAsync(template, cancellationToken);

            await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken.None);

            // Only a template that is not archived yet gets the time, so archiving it again changes nothing. The
            // update also waits for an event that is being attached to the template, which is then detached below.
            await db.Templates
                .Where(row => row.Id == template.Id && row.ArchivedAt == null)
                .ExecuteUpdateAsync(row => row.SetProperty(t => t.ArchivedAt, time.UtcNow()), CancellationToken.None);
            await db.Events
                .Where(@event => @event.TemplateId == template.Id)
                .ExecuteUpdateAsync(@event => @event.SetProperty(e => e.TemplateId, (int?)null), CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);

            await db.Entry(template).ReloadAsync(cancellationToken);
        }

        return TypedResults.Ok(TemplateResponse.From(template));
    }
}