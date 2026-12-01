namespace EsignatureDemo.Models;

public class Document : IAccountOwned
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public int TemplateId { get; set; }
    public int? SubmissionId { get; set; }
    public int? AttendeeId { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public DateTime CreatedAt { get; private set; }

    public Account Account { get; set; } = null!;
    public Template Template { get; set; } = null!;
    public Submission? Submission { get; set; }
    public Attendee? Attendee { get; set; }

    public Status Status => Submission?.Status ?? Status.Draft;
}