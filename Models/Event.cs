using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Models;

public enum EventKind
{
    Meeting,
    Conference,
    Sport,
}

[Index(nameof(Slug), IsUnique = true)]
public class Event : IAccountOwned
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public int? TemplateId { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public EventKind Kind { get; set; }
    public DateOnly StartsOn { get; set; }
    public string? Description { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public DateTime CreatedAt { get; private set; }

    public Account Account { get; set; } = null!;
    public Template? Template { get; set; }
    public List<Attendee> Attendees { get; } = [];

    public bool IsRegistrationOpen(DateOnly today) => TemplateId is not null && ArchivedAt is null && StartsOn >= today;
}