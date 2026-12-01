using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;

using EsignatureDemo.Contracts;
using EsignatureDemo.Data;
using EsignatureDemo.Infrastructure;
using EsignatureDemo.Models;
using EsignatureDemo.Signing;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Endpoints;

public static class EventEndpoints
{
    private const string SlugAlphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    public static void MapEventEndpoints(this IEndpointRouteBuilder routes)
    {
        var events = routes.MapGroup("/events").RequireAuthorization();

        events.MapGet("/", ListEvents);
        events.MapPost("/", CreateEvent);
        events.MapGet("/{id:int:min(1)}", GetEvent);
        events.MapPatch("/{id:int:min(1)}", UpdateEvent);
        events.MapPost("/{id:int:min(1)}/archive", ArchiveEvent);
        events.MapGet("/{id:int:min(1)}/attendees", ListAttendees);
        events.MapGet("/{id:int:min(1)}/template", GetEventTemplate);
        events.MapPut("/{id:int:min(1)}/template", AttachTemplate);
        events.MapPost("/{id:int:min(1)}/template", UploadTemplate).AcceptsUploads();
    }

    private sealed record EventRow(Event Event, TemplateSummary? Template, int AttendeesCount, int SignedCount)
    {
        public EventResponse ToResponse(DateOnly today) => new(
            Event.Id,
            Event.Slug,
            Event.Name,
            Event.Kind,
            Event.StartsOn,
            Event.Description,
            Event.IsRegistrationOpen(today),
            Template,
            AttendeesCount,
            SignedCount,
            Event.ArchivedAt,
            Event.CreatedAt);
    }

    private static IQueryable<EventRow> SelectRows(this IQueryable<Event> events) => events.AsNoTracking().Select(@event => new EventRow(
        @event,
        @event.Template == null ? null : new TemplateSummary(@event.Template.Id, @event.Template.Name),
        @event.Attendees.Count,
        @event.Attendees.Count(attendee => attendee.Submitter.CompletedAt != null)));

    private static Task<Event?> FindEventAsync(AppDbContext db, ClaimsPrincipal user, int id, CancellationToken cancellationToken) =>
        db.Events.OwnedBy(user).FirstOrDefaultAsync(@event => @event.Id == id, cancellationToken);

    private static async Task<EventResponse> ResponseAsync(AppDbContext db, Event @event, TimeProvider time, CancellationToken cancellationToken) =>
        (await db.Events.Where(row => row.Id == @event.Id).SelectRows().SingleAsync(cancellationToken)).ToResponse(time.Today());

    private static async Task<Ok<PagedResponse<EventResponse, ArchiveCounts>>> ListEvents(
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken,
        bool archived = false,
        [Range(1, Pagination.MaxPage)] int page = 1)
    {
        var events = db.Events.OwnedBy(user);
        var today = time.Today();
        var (rows, hasNextPage) = await events
            .Where(@event => @event.ArchivedAt != null == archived)
            .OrderBy(@event => @event.StartsOn)
            .ThenBy(@event => @event.Id)
            .SelectRows()
            .ToPageAsync(page, cancellationToken);
        var counts = new ArchiveCounts(
            await events.CountAsync(@event => @event.ArchivedAt == null, cancellationToken),
            await events.CountAsync(@event => @event.ArchivedAt != null, cancellationToken));

        return TypedResults.Ok(new PagedResponse<EventResponse, ArchiveCounts>(
            [.. rows.Select(row => row.ToResponse(today))],
            page,
            hasNextPage,
            counts));
    }

    private static async Task<Results<Created<EventResponse>, UnprocessableEntity<ApiError>>> CreateEvent(
        EventCreateRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (request.StartsOn < time.Today())
        {
            return ApiResults.Invalid(Messages.PastDate, "startsOn");
        }

        var @event = new Event
        {
            AccountId = user.GetAccountId(),
            Slug = RandomNumberGenerator.GetString(SlugAlphabet, 14),
            Name = request.Name!.Trim(),
            Kind = request.Kind!.Value,
            StartsOn = request.StartsOn!.Value,
            Description = request.Description.NullIfBlank(),
        };

        db.Events.Add(@event);
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Created($"/api/events/{@event.Id}", await ResponseAsync(db, @event, time, cancellationToken));
    }

    private static async Task<Results<Ok<EventResponse>, NotFound>> GetEvent(
        int id,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var row = await db.Events.OwnedBy(user).Where(@event => @event.Id == id).SelectRows().FirstOrDefaultAsync(cancellationToken);

        return row is null ? TypedResults.NotFound() : TypedResults.Ok(row.ToResponse(time.Today()));
    }

    private static async Task<Results<Ok<EventResponse>, NotFound, UnprocessableEntity<ApiError>>> UpdateEvent(
        int id,
        EventUpdateRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var @event = await FindEventAsync(db, user, id, cancellationToken);

        if (@event is null || @event.ArchivedAt is not null)
        {
            return TypedResults.NotFound();
        }

        if (request.StartsOn is { } startsOn && startsOn != @event.StartsOn && startsOn < time.Today())
        {
            return ApiResults.Invalid(Messages.PastDate, "startsOn");
        }

        @event.Name = request.Name?.Trim() ?? @event.Name;
        @event.Kind = request.Kind ?? @event.Kind;
        @event.StartsOn = request.StartsOn ?? @event.StartsOn;

        if (request.HasDescription)
        {
            @event.Description = request.Description.NullIfBlank();
        }

        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(await ResponseAsync(db, @event, time, cancellationToken));
    }

    private static async Task<Results<Ok<EventResponse>, NotFound>> ArchiveEvent(
        int id,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        // Only an event that is not archived yet gets the time, so archiving it again changes nothing.
        await db.Events
            .OwnedBy(user)
            .Where(@event => @event.Id == id && @event.ArchivedAt == null)
            .ExecuteUpdateAsync(@event => @event.SetProperty(e => e.ArchivedAt, time.UtcNow()), cancellationToken);

        var row = await db.Events.OwnedBy(user).Where(@event => @event.Id == id).SelectRows().FirstOrDefaultAsync(cancellationToken);

        return row is null ? TypedResults.NotFound() : TypedResults.Ok(row.ToResponse(time.Today()));
    }

    private static async Task<Results<Ok<PagedResponse<AttendeeResponse>>, NotFound>> ListAttendees(
        int id,
        ClaimsPrincipal user,
        AppDbContext db,
        CancellationToken cancellationToken,
        [Range(1, Pagination.MaxPage)] int page = 1)
    {
        if (!await db.Events.OwnedBy(user).AnyAsync(@event => @event.Id == id, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var (rows, hasNextPage) = await db.Attendees
            .AsNoTracking()
            .Where(attendee => attendee.EventId == id)
            .Include(attendee => attendee.Submitter)
            .Include(attendee => attendee.Document!.Submission!.Submitters)
            .OrderByDescending(attendee => attendee.CreatedAt)
            .ThenByDescending(attendee => attendee.Id)
            .ToPageAsync(page, cancellationToken);

        return TypedResults.Ok(new PagedResponse<AttendeeResponse>([.. rows.Select(AttendeeResponse.From)], page, hasNextPage));
    }

    private static async Task<Results<Ok<EventTemplateResponse>, NotFound>> GetEventTemplate(
        int id,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        CancellationToken cancellationToken)
    {
        var @event = await db.Events.AsNoTracking()
            .OwnedBy(user)
            .Include(@event => @event.Template)
            .FirstOrDefaultAsync(@event => @event.Id == id, cancellationToken);

        if (@event is not { ArchivedAt: null, Template: { } template })
        {
            return TypedResults.NotFound();
        }

        var otherEvents = await db.Events
            .OwnedBy(user)
            .Where(other => other.TemplateId == template.Id && other.ArchivedAt == null && other.Id != @event.Id)
            .OrderBy(other => other.StartsOn)
            .Select(other => new EventSummary(other.Id, other.Name))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new EventTemplateResponse(
            TemplateResponse.From(template),
            docuseal.BuilderToken(user.GetAccountEmail(), template),
            otherEvents));
    }

    private static async Task<Results<Ok<EventResponse>, NotFound, UnprocessableEntity<ApiError>>> AttachTemplate(
        int id,
        EventTemplateRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var @event = await FindEventAsync(db, user, id, cancellationToken);

        if (@event is null || @event.ArchivedAt is not null)
        {
            return TypedResults.NotFound();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // The template stays locked until the event points at it. Archiving the template at the same moment waits for
        // that and then detaches this event as well, instead of leaving it on an archived template.
        var template = await db.Templates
            .FromSql($"""
                SELECT * FROM templates
                WHERE id = {request.TemplateId} AND account_id = {@event.AccountId} AND archived_at IS NULL AND reusable
                FOR SHARE
                """)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (template is null)
        {
            return ApiResults.Invalid(Messages.OwnTemplate, "templateId");
        }

        @event.TemplateId = template.Id;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return TypedResults.Ok(await ResponseAsync(db, @event, time, cancellationToken));
    }

    private static async Task<Results<Created<EventResponse>, NotFound, UnprocessableEntity<ApiError>>> UploadTemplate(
        int id,
        IFormFileCollection files,
        [FromForm] string? name,
        ClaimsPrincipal user,
        AppDbContext db,
        DocusealService docuseal,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var @event = await FindEventAsync(db, user, id, cancellationToken);

        if (@event is null || @event.ArchivedAt is not null)
        {
            return TypedResults.NotFound();
        }

        var pdfs = files.GetFiles("files");

        if (Uploads.Validate(pdfs) is { } error)
        {
            return ApiResults.Invalid(error, "files");
        }

        var template = await docuseal.CreateTemplateAsync(@event.AccountId, user.GetAccountName(), pdfs, name, reusable: true, cancellationToken);

        @event.Template = template;

        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            await docuseal.DiscardTemplateAsync(template);

            throw;
        }

        return TypedResults.Created($"/api/events/{@event.Id}/template", await ResponseAsync(db, @event, time, cancellationToken));
    }
}