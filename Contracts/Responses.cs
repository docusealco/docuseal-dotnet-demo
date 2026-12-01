using System.Text.Json.Serialization;

using EsignatureDemo.Models;

namespace EsignatureDemo.Contracts;

public record ApiError(
    string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IDictionary<string, string[]>? Errors = null);

public record PagedResponse<T>(IReadOnlyList<T> Data, int Page, bool HasNextPage);

public record PagedResponse<T, TCounts>(IReadOnlyList<T> Data, int Page, bool HasNextPage, TCounts Counts)
    : PagedResponse<T>(Data, Page, HasNextPage);

public record ArchiveCounts(int Active, int Archived);

public record DocumentCounts(int All, int Registrations, int OneOff, int Archived);

public record AccountResponse(int Id, string Name, string Email)
{
    public static AccountResponse From(Account account) => new(account.Id, account.Name, account.Email);
}

public record SessionResponse(AccountResponse? Account);

public record DemoAccountResponse(string Name, string Email);

public record DocusealConfigResponse(bool Configured, string EmbedHost, string FormUrl, string TemplateFormUrl);

public record ConfigResponse(
    DocusealConfigResponse Docuseal,
    bool HasAccounts,
    IReadOnlyList<DemoAccountResponse> DemoAccounts,
    string? DemoEventSlug);

public record TemplateSummary(int Id, string Name);

public record EventSummary(int Id, string Name);

public record EventResponse(
    int Id,
    string Slug,
    string Name,
    EventKind Kind,
    DateOnly StartsOn,
    string? Description,
    bool RegistrationOpen,
    TemplateSummary? Template,
    int AttendeesCount,
    int SignedCount,
    DateTime? ArchivedAt,
    DateTime CreatedAt);

public record AttendeeResponse(
    int Id,
    string Name,
    string Email,
    Status Status,
    DateTime? SignedAt,
    string SigningSlug,
    int? DocumentId,
    bool DocumentArchived,
    DateTime CreatedAt)
{
    public static AttendeeResponse From(Attendee attendee) => new(
        attendee.Id,
        attendee.Name,
        attendee.Email,
        attendee.Document?.Status ?? attendee.Submitter.Status,
        attendee.Submitter.CompletedAt,
        attendee.Submitter.Slug,
        attendee.Document?.Id,
        attendee.Document?.ArchivedAt is not null,
        attendee.CreatedAt);
}

public record TemplateResponse(
    int Id,
    string Name,
    string Slug,
    IReadOnlyList<string> Roles,
    bool Reusable,
    DateTime? ArchivedAt,
    DateTime CreatedAt)
{
    public static TemplateResponse From(Template template, IReadOnlyList<string>? roles = null) => new(
        template.Id,
        template.Name,
        template.Slug,
        roles ?? template.Roles,
        template.Reusable,
        template.ArchivedAt,
        template.CreatedAt);
}

public record TemplateDetailResponse(
    int Id,
    string Name,
    string Slug,
    IReadOnlyList<string> Roles,
    bool Reusable,
    DateTime? ArchivedAt,
    DateTime CreatedAt,
    string BuilderToken)
    : TemplateResponse(Id, Name, Slug, Roles, Reusable, ArchivedAt, CreatedAt);

public record EventTemplateResponse(TemplateResponse Template, string BuilderToken, IReadOnlyList<EventSummary> OtherEvents);

public record TemplatePreviewResponse(TemplateResponse Template, string Role, string Token);

public record SignerResponse(string Name, string? Email, string? Role, Status Status, string SigningSlug, DateTime? CompletedAt)
{
    public static SignerResponse From(Submitter submitter) => new(
        submitter.Name,
        submitter.Email,
        submitter.Role,
        submitter.Status,
        submitter.Slug,
        submitter.CompletedAt);
}

public record DocumentResponse(
    int Id,
    Status Status,
    TemplateResponse Template,
    EventSummary? Event,
    IReadOnlyList<SignerResponse> Signers,
    DateTime? CompletedAt,
    DateTime? ArchivedAt,
    DateTime CreatedAt)
{
    public static DocumentResponse From(Document document, IReadOnlyList<string>? roles = null) => new(
        document.Id,
        document.Status,
        TemplateResponse.From(document.Template, roles),
        document.Attendee is { Event: var @event } ? new EventSummary(@event.Id, @event.Name) : null,
        [.. (document.Submission?.Submitters ?? []).OrderBy(submitter => submitter.Id).Select(SignerResponse.From)],
        document.Submission?.CompletedAt,
        document.ArchivedAt,
        document.CreatedAt);
}

public record DocumentDetailResponse(
    int Id,
    Status Status,
    TemplateResponse Template,
    EventSummary? Event,
    IReadOnlyList<SignerResponse> Signers,
    DateTime? CompletedAt,
    DateTime? ArchivedAt,
    DateTime CreatedAt,
    string? BuilderToken,
    string? PreviewToken)
    : DocumentResponse(Id, Status, Template, Event, Signers, CompletedAt, ArchivedAt, CreatedAt);

public record RegistrationResponse(string Name, string SigningSlug, bool Completed);

public record PublicEventResponse(
    string Slug,
    string Name,
    EventKind Kind,
    DateOnly StartsOn,
    string? Description,
    string OrganizerName,
    string? DocumentName,
    bool RegistrationOpen,
    RegistrationResponse? Registration);

public record PublicEventSummary(string Slug, string Name, EventKind Kind, DateOnly StartsOn);

public record PublicSubmitterResponse(
    string Slug,
    string Name,
    string? Email,
    Status Status,
    DateTime? CompletedAt,
    string DocumentName,
    string OrganizerName,
    PublicEventSummary? Event);