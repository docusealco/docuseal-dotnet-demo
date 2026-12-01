using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Models;

[Index(nameof(DocusealId), IsUnique = true)]
[Index(nameof(Slug), IsUnique = true)]
[Index(nameof(ExternalId), IsUnique = true)]
public class Template : IAccountOwned
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public required string Name { get; set; }
    public int DocusealId { get; set; }
    public required string Slug { get; set; }
    public required string ExternalId { get; set; }
    public bool Reusable { get; set; } = true;
    public List<string> Roles { get; set; } = [];
    public DateTime? ArchivedAt { get; set; }
    public DateTime CreatedAt { get; private set; }

    public Account Account { get; set; } = null!;
    public List<Event> Events { get; } = [];
}