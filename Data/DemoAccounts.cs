using EsignatureDemo.Models;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Data;

public static class DemoAccounts
{
    public const string Password = "password";

    public static readonly IReadOnlyList<(string Name, string Email)> All =
    [
        ("Northside Tech Meetups", "northside@example.com"),
        ("Lakeshore Running Club", "lakeshore@example.com"),
        ("Summit Events Co", "summit@example.com"),
    ];

    public static readonly string[] Emails = [.. All.Select(account => account.Email)];

    public static async Task SeedAsync(AppDbContext db, IPasswordHasher<Account> hasher, CancellationToken cancellationToken)
    {
        var existing = await db.Accounts
            .Where(account => Emails.Contains(account.Email))
            .Select(account => account.Email)
            .ToListAsync(cancellationToken);

        foreach (var (name, email) in All.Where(demo => !existing.Contains(demo.Email)))
        {
            var account = new Account { Name = name, Email = email };
            account.PasswordHash = hasher.HashPassword(account, Password);

            db.Accounts.Add(account);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}