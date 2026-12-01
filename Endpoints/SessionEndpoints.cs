using System.Security.Claims;

using EsignatureDemo.Contracts;
using EsignatureDemo.Data;
using EsignatureDemo.Infrastructure;
using EsignatureDemo.Models;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace EsignatureDemo.Endpoints;

public static class SessionEndpoints
{
    public static void MapSessionEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/session", GetSession);
        routes.MapPost("/session", Login);
        routes.MapPost("/session/demo", LoginAsDemo);
        routes.MapDelete("/session", Logout);
        routes.MapPost("/accounts", Signup);
    }

    private static Task SignInAsync(HttpContext context, Account account) =>
        context.SignInAsync(AccountClaims.CreatePrincipal(account), new AuthenticationProperties { IsPersistent = true });

    private static Ok<SessionResponse> GetSession(ClaimsPrincipal user) => TypedResults.Ok(new SessionResponse(
        user.Identity?.IsAuthenticated == true
            ? new AccountResponse(user.GetAccountId(), user.GetAccountName(), user.GetAccountEmail())
            : null));

    private static async Task<Results<Ok<SessionResponse>, UnprocessableEntity<ApiError>>> Login(
        LoginRequest request,
        HttpContext context,
        AppDbContext db,
        IPasswordHasher<Account> hasher,
        CancellationToken cancellationToken)
    {
        var account = await AuthenticateAsync(db, hasher, request.Email?.Trim().ToLowerInvariant(), request.Password, cancellationToken);

        if (account is null)
        {
            return ApiResults.Invalid(Messages.Credentials);
        }

        await SignInAsync(context, account);

        return TypedResults.Ok(new SessionResponse(AccountResponse.From(account)));
    }

    // A demo account is one that was created by the seeder: it has a demo email and the demo password.
    private static async Task<Results<Ok<SessionResponse>, UnprocessableEntity<ApiError>>> LoginAsDemo(
        DemoLoginRequest request,
        HttpContext context,
        AppDbContext db,
        IPasswordHasher<Account> hasher,
        CancellationToken cancellationToken)
    {
        var account = DemoAccounts.Emails.Contains(request.Email)
            ? await AuthenticateAsync(db, hasher, request.Email, DemoAccounts.Password, cancellationToken)
            : null;

        if (account is null)
        {
            return ApiResults.Invalid(Messages.DemoAccount);
        }

        await SignInAsync(context, account);

        return TypedResults.Ok(new SessionResponse(AccountResponse.From(account)));
    }

    private static async Task<Account?> AuthenticateAsync(
        AppDbContext db,
        IPasswordHasher<Account> hasher,
        string? email,
        string? password,
        CancellationToken cancellationToken)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(account => account.Email == email, cancellationToken);

        return account is not null
            && hasher.VerifyHashedPassword(account, account.PasswordHash, password ?? "") != PasswordVerificationResult.Failed
            ? account
            : null;
    }

    private static async Task<NoContent> Logout(HttpContext context, CancellationToken cancellationToken)
    {
        await context.SignOutAsync();
        await context.Session.LoadAsync(cancellationToken);
        context.Session.Clear();

        return TypedResults.NoContent();
    }

    private static async Task<Results<Created<SessionResponse>, UnprocessableEntity<ApiError>>> Signup(
        SignupRequest request,
        HttpContext context,
        AppDbContext db,
        IPasswordHasher<Account> hasher,
        CancellationToken cancellationToken)
    {
        var account = new Account { Name = request.Name!.Trim(), Email = request.Email!.Trim().ToLowerInvariant() };

        if (await db.Accounts.AnyAsync(existing => existing.Email == account.Email, cancellationToken))
        {
            return ApiResults.Invalid(Messages.EmailTaken, "email");
        }

        account.PasswordHash = hasher.HashPassword(account, request.Password!);
        db.Accounts.Add(account);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ApiResults.Invalid(Messages.EmailTaken, "email");
        }

        await SignInAsync(context, account);

        return TypedResults.Created("/api/session", new SessionResponse(AccountResponse.From(account)));
    }
}