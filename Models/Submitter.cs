using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Models;

[Index(nameof(DocusealId), IsUnique = true)]
[Index(nameof(Slug), IsUnique = true)]
[Index(nameof(ExternalId), IsUnique = true)]
public class Submitter
{
    public int Id { get; set; }
    public int SubmissionId { get; set; }
    public int DocusealId { get; set; }
    public required string Slug { get; set; }
    public required string ExternalId { get; set; }
    public required string Name { get; set; }
    public string? Email { get; set; }
    public string? Role { get; set; }
    public DateTime? OpenedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? DeclinedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime CreatedAt { get; private set; }

    public Submission Submission { get; set; } = null!;
    public Attendee? Attendee { get; set; }

    public Status Status => this switch
    {
        { CompletedAt: not null } => Status.Completed,
        { DeclinedAt: not null } => Status.Declined,
        { StartedAt: not null } => Status.Started,
        { OpenedAt: not null } => Status.Opened,
        _ => Status.Awaiting,
    };
}