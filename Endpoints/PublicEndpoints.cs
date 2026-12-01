using EsignatureDemo.Contracts;
using EsignatureDemo.Data;
using EsignatureDemo.Infrastructure;
using EsignatureDemo.Models;
using EsignatureDemo.Signing;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace EsignatureDemo.Endpoints;

public static class PublicEndpoints
{
    public static void MapPublicEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/public");

        group.MapGet("/events/{slug}", GetEvent);
        group.MapPost("/events/{slug}/registrations", Register);
        group.MapGet("/submitters/{slug}", GetSubmitter);
        group.MapGet("/submitters/{slug}/download", DownloadSignedCopy);
    }

    private static string RegistrationKey(Event @event) => $"registration:{@event.Id}";

    private static Task<Event?> FindEventAsync(IQueryable<Event> events, string slug, CancellationToken cancellationToken) => events
        .Include(@event => @event.Account)
        .Include(@event => @event.Template)
        .FirstOrDefaultAsync(@event => @event.Slug == slug && @event.ArchivedAt == null, cancellationToken);

    private static Task<Submitter?> FindSubmitterAsync(AppDbContext db, string slug, CancellationToken cancellationToken) => db.Submitters
        .AsNoTracking()
        .Include(submitter => submitter.Submission.Template)
        .Include(submitter => submitter.Submission.Account)
        .Include(submitter => submitter.Attendee!.Event)
        .FirstOrDefaultAsync(submitter => submitter.Slug == slug, cancellationToken);

    private static async Task<Results<Ok<PublicEventResponse>, NotFound>> GetEvent(
        string slug,
        HttpContext context,
        AppDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var @event = await FindEventAsync(db.Events.AsNoTracking(), slug, cancellationToken);

        if (@event is null)
        {
            return TypedResults.NotFound();
        }

        await context.Session.LoadAsync(cancellationToken);

        var signingSlug = context.Session.GetString(RegistrationKey(@event));
        var registration = signingSlug is null
            ? null
            : await db.Attendees
                .Where(attendee => attendee.EventId == @event.Id && attendee.Submitter.Slug == signingSlug)
                .Select(attendee => new RegistrationResponse(attendee.Name, attendee.Submitter.Slug, attendee.Submitter.CompletedAt != null))
                .FirstOrDefaultAsync(cancellationToken);

        return TypedResults.Ok(new PublicEventResponse(
            @event.Slug,
            @event.Name,
            @event.Kind,
            @event.StartsOn,
            @event.Description,
            @event.Account.Name,
            @event.Template?.Name,
            @event.IsRegistrationOpen(time.Today()),
            registration));
    }

    private static async Task<Results<Created<RegistrationResponse>, NotFound, UnprocessableEntity<ApiError>, JsonHttpResult<ApiError>>> Register(
        string slug,
        RegistrationRequest request,
        HttpContext context,
        AppDbContext db,
        DocusealService docuseal,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var @event = await FindEventAsync(db.Events, slug, cancellationToken);
        var today = time.Today();

        if (@event is null)
        {
            return TypedResults.NotFound();
        }

        if (@event.Template is null || !@event.IsRegistrationOpen(today))
        {
            return ApiResults.Invalid(@event.StartsOn < today ? Messages.RegistrationClosed : Messages.RegistrationNotOpen);
        }

        var name = request.Name!.Trim();
        var email = request.Email!.Trim().ToLowerInvariant();

        if (await db.Attendees.AnyAsync(attendee => attendee.EventId == @event.Id && attendee.Email == email, cancellationToken))
        {
            return ApiResults.Invalid(Messages.AlreadyRegistered, "email");
        }

        Submission submission;

        try
        {
            var signer = new Signer(name, email)
            {
                Values = new() { ["Full Name"] = name },
                Metadata = new() { ["event_id"] = @event.Id },
            };

            submission = await docuseal.CreateSubmissionAsync(@event.Template, [signer], sendEmail: false, subject: null, body: null, cancellationToken);
        }
        catch (DocusealException)
        {
            return ApiResults.BadGateway(Messages.RegistrationUnavailable);
        }

        var submitter = submission.Submitters[0];

        db.Documents.Add(new Document
        {
            AccountId = @event.AccountId,
            Template = @event.Template,
            Submission = submission,
            Attendee = new Attendee { AccountId = @event.AccountId, Event = @event, Submitter = submitter, Name = name, Email = email },
        });

        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            await docuseal.DiscardSubmissionAsync(submission);

            // Another registration with this email got in first.
            if (exception is DbUpdateException
                {
                    InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: Attendee.EventEmailIndex },
                })
            {
                return ApiResults.Invalid(Messages.AlreadyRegistered, "email");
            }

            throw;
        }

        await context.Session.LoadAsync(cancellationToken);
        context.Session.SetString(RegistrationKey(@event), submitter.Slug);

        return TypedResults.Created($"/api/public/submitters/{submitter.Slug}", new RegistrationResponse(name, submitter.Slug, false));
    }

    private static async Task<Results<Ok<PublicSubmitterResponse>, NotFound>> GetSubmitter(
        string slug,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var submitter = await FindSubmitterAsync(db, slug, cancellationToken);

        if (submitter is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(new PublicSubmitterResponse(
            submitter.Slug,
            submitter.Name,
            submitter.Email,
            submitter.Status,
            submitter.CompletedAt,
            submitter.Submission.Template.Name,
            submitter.Submission.Account.Name,
            submitter.Attendee is { Event: var @event } ? new PublicEventSummary(@event.Slug, @event.Name, @event.Kind, @event.StartsOn) : null));
    }

    private static async Task<Results<FileStreamHttpResult, NotFound>> DownloadSignedCopy(
        string slug,
        AppDbContext db,
        DocusealService docuseal,
        CancellationToken cancellationToken)
    {
        var submitter = await FindSubmitterAsync(db, slug, cancellationToken);
        var file = submitter is null ? null : await docuseal.GetSignedDocumentAsync(submitter.Submission, cancellationToken);

        return file is null ? TypedResults.NotFound() : TypedResults.Stream(file.Content, file.ContentType, file.FileName);
    }
}