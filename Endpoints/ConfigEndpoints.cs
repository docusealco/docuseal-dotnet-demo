using EsignatureDemo.Contracts;
using EsignatureDemo.Data;
using EsignatureDemo.Infrastructure;
using EsignatureDemo.Signing;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EsignatureDemo.Endpoints;

public static class ConfigEndpoints
{
    public static void MapConfigEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/config", GetConfig);
    }

    private static async Task<Ok<ConfigResponse>> GetConfig(
        AppDbContext db,
        IOptions<DocusealOptions> options,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var docuseal = options.Value;
        var today = time.Today();
        var existing = await db.Accounts
            .Where(account => DemoAccounts.Emails.Contains(account.Email))
            .Select(account => account.Email)
            .ToListAsync(cancellationToken);
        var demoEventSlug = await db.Events
            .Where(@event => DemoAccounts.Emails.Contains(@event.Account.Email))
            .Where(@event => @event.TemplateId != null && @event.ArchivedAt == null && @event.StartsOn >= today)
            .OrderBy(@event => @event.StartsOn)
            .Select(@event => @event.Slug)
            .FirstOrDefaultAsync(cancellationToken);

        return TypedResults.Ok(new ConfigResponse(
            new DocusealConfigResponse(docuseal.IsConfigured, docuseal.EmbedHost, docuseal.FormUrl, docuseal.TemplateFormUrl),
            await db.Accounts.AnyAsync(cancellationToken),
            [.. DemoAccounts.All.Where(demo => existing.Contains(demo.Email)).Select(demo => new DemoAccountResponse(demo.Name, demo.Email))],
            demoEventSlug));
    }
}