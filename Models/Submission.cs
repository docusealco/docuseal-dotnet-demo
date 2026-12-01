using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Models;

[Index(nameof(DocusealId), IsUnique = true)]
public class Submission
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public int TemplateId { get; set; }
    public int DocusealId { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? ExpiredAt { get; set; }
    public DateTime CreatedAt { get; private set; }

    public Account Account { get; set; } = null!;
    public Template Template { get; set; } = null!;
    public List<Submitter> Submitters { get; } = [];

    public Status Status
    {
        get
        {
            if (ExpiredAt is not null && CompletedAt is null)
            {
                return Status.Expired;
            }

            Status[] order = [Status.Declined, Status.Awaiting, Status.Opened, Status.Started, Status.Completed];
            var statuses = Submitters.Select(submitter => submitter.Status).ToHashSet();

            return order.Where(statuses.Contains).DefaultIfEmpty(Status.Awaiting).First();
        }
    }
}