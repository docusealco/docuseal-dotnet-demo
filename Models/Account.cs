using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Models;

[Index(nameof(Email), IsUnique = true)]
public class Account
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public string PasswordHash { get; set; } = "";
    public DateTime CreatedAt { get; private set; }
}