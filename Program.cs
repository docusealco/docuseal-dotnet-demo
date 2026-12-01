using System.Text.Json;
using System.Text.Json.Serialization;

using EsignatureDemo.Data;
using EsignatureDemo.Endpoints;
using EsignatureDemo.Infrastructure;
using EsignatureDemo.Models;
using EsignatureDemo.Signing;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

// The React app in client/ builds into client/dist, which serves as the web root instead of wwwroot.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, WebRootPath = "client/dist" });

var connectionString = builder.Configuration.GetConnectionString("Default");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Connection string 'Default' is not configured.");
}

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

builder.Services.AddOptions<DocusealOptions>()
    .Bind(builder.Configuration)
    .Validate(options => options.HasValidHost, "DOCUSEAL_HOST must be a host name such as docuseal.com, without a scheme or a path.")
    .ValidateOnStart();
builder.Services.AddHttpClient<DocusealService>();
builder.Services.AddSingleton<IPasswordHasher<Account>, PasswordHasher<Account>>();
builder.Services.AddSingleton(TimeProvider.System);

// Cookies are encrypted with Data Protection keys; keeping the keys in the database lets sessions survive restarts.
// The application name keeps the keys usable when the app runs from another folder, such as /app in the container.
builder.Services.AddDataProtection().SetApplicationName("EsignatureDemo").PersistKeysToDbContext<AppDbContext>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        // JSON endpoints already answer 401 instead of redirecting; the file downloads would still redirect.
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;

            return Task.CompletedTask;
        };
        // The cookie can outlive its account, so the account is checked on every request.
        options.Events.OnValidatePrincipal = async context =>
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var accountId = context.Principal!.GetAccountId();

            if (!await db.Accounts.AnyAsync(account => account.Id == accountId, context.HttpContext.RequestAborted))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
            }
        };
    });
builder.Services.AddAuthorization();

// Session state (the registrations a browser has made) lives in PostgreSQL through the distributed cache, which
// creates its own table.
builder.Services.AddDistributedPostgresCache(options =>
{
    options.ConnectionString = connectionString;
    options.SchemaName = "public";
    options.TableName = "session_cache";
    options.CreateIfNotExists = true;
});
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromDays(7);
    options.Cookie.MaxAge = TimeSpan.FromDays(7);
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));
// A request that cannot be bound is an exception in every environment, not only in Development, so that
// ApiExceptionHandler answers it the same way everywhere.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.AddValidation();
// Registered before the default writer so that it gets the first say.
builder.Services.AddSingleton<IProblemDetailsWriter, ApiErrorWriter>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddHealthChecks();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    await db.Database.MigrateAsync();

    // `dotnet run -- seed` creates the demo accounts and exits.
    if (args is ["seed"])
    {
        await DemoAccounts.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<Account>>(), CancellationToken.None);

        return;
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        if (context.Context.Request.Path.StartsWithSegments("/assets"))
        {
            context.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        }
    },
});

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// The framework's CSRF protection judges a request by Sec-Fetch-Site and Origin, but enforces its verdict only where
// a form is read. This API is mostly JSON, so the verdict is enforced here for every cross-site unsafe request.
app.Use(async (context, next) =>
{
    var verdict = await context.RequestServices.GetRequiredService<ICsrfProtection>().ValidateAsync(context);

    if (verdict.IsAllowed)
    {
        await next(context);
    }
    else
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
    }
});

var api = app.MapGroup("/api");

api.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = (context, _) => context.Response.WriteAsJsonAsync(new { status = "ok" }),
});
api.MapConfigEndpoints();
api.MapSessionEndpoints();
api.MapEventEndpoints();
api.MapTemplateEndpoints();
api.MapDocumentEndpoints();
api.MapPublicEndpoints();
api.MapWebhookEndpoints();
api.MapFallback(() => TypedResults.NotFound());

app.MapFallbackToFile("index.html");

await app.RunAsync();