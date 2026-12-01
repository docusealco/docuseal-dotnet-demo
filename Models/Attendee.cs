using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Models;

[Index(nameof(EventId), nameof(Email), IsUnique = true, Name = EventEmailIndex)]
public class Attendee
{
    public const string EventEmailIndex = "ix_attendees_event_id_email";

    public int Id { get; set; }
    public int AccountId { get; set; }
    public int EventId { get; set; }
    public int SubmitterId { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public DateTime CreatedAt { get; private set; }

    public Account Account { get; set; } = null!;
    public Event Event { get; set; } = null!;
    public Submitter Submitter { get; set; } = null!;
    public Document? Document { get; set; }
}