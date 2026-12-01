using System.Globalization;
using System.Security.Claims;

using EsignatureDemo.Models;

using Microsoft.AspNetCore.Authentication.Cookies;

namespace EsignatureDemo.Infrastructure;

public static class AccountClaims
{
    public static ClaimsPrincipal CreatePrincipal(Account account) => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, account.Id.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, account.Name),
            new Claim(ClaimTypes.Email, account.Email),
        ],
        CookieAuthenticationDefaults.AuthenticationScheme));

    public static int GetAccountId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);

    public static IQueryable<T> OwnedBy<T>(this IQueryable<T> records, ClaimsPrincipal user)
        where T : class, IAccountOwned
    {
        var accountId = user.GetAccountId();

        return records.Where(record => record.AccountId == accountId);
    }

    public static string GetAccountName(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Name)!;

    public static string GetAccountEmail(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Email)!;
}