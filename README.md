# DocuSeal E-signature .NET Demo App

This is a small multi-tenant app that shows how to embed [DocuSeal](https://www.docuseal.com) document signing into your
own product. Organizers sign in to their account, create events and attach waivers and agreements. Attendees open
a shared link, register and sign the documents without leaving the app.

Event registration is just the example used here. If your product has customers with their own data and users
who need to sign documents, similar implementation details apply, whether it serves lending, insurance,
healthcare, real estate, HR, legal or any other industry.

This is a reference implementation, not a production service. Use it as a starting point for your own integration.

**[Live demo](https://embed.docuseal.tech/)**

| Form builder inside the app | Signing on the registration page |
|---|---|
| ![Embedded form builder](docs/screenshots/builder.png) | ![Embedded signing form](docs/screenshots/signing.png) |

## How it works

1. Sign in with one of the demo accounts on the sign-in page, or create your own account.
2. Create an event and upload one or more PDFs, or reuse a document the account already has.
3. Mark the fields in the form builder. Changes are saved automatically.
4. Share the registration link.
5. An attendee opens the link, enters a name and an email, signs the document and downloads a signed copy.
6. The event page lists the attendees with their status: awaiting signature, opened or signed. For signed
   attendees the organizer can view the document in the app or download the PDF.

This multi-tenant app uses a single DocuSeal API key and a single DocuSeal user account. Access control between
tenants is implemented on the application side, while all documents created through the API and the embedded
builder and signing form are managed by that one DocuSeal account.

## Getting started

Requires the .NET 11 SDK, Node.js 26+ (to build the single-page app) and PostgreSQL. The app has two parts:

- a JSON API on ASP.NET Core minimal APIs with Entity Framework Core, in the project root. DocuSeal is called
  through the official [.NET SDK](https://www.nuget.org/packages/Docuseal);
- a React single-page app built with Vite, React Router and Tailwind CSS v4, in `client/`. The builder and the
  signing form are the [`@docuseal/react`](https://github.com/docusealco/docuseal-react) components.

The server serves the built single-page app next to the API, so everything runs on one port.

```sh
dotnet user-secrets set DOCUSEAL_API_KEY "..."        # see Configuration for the other settings
dotnet user-secrets set DOCUSEAL_USER_EMAIL "..."
npm --prefix client ci                                # installs the packages of the single-page app
npm --prefix client run build                         # builds it into client/dist
dotnet run -- seed                                    # creates the database, the tables and the demo accounts
dotnet run                                            # http://localhost:5000
```

On macOS port 5000 is usually taken by AirPlay Receiver. Pick another one with
`dotnet run --urls http://localhost:5050`.

Every start creates the database if needed and applies the EF Core migrations in `Migrations/`. `dotnet run -- seed`
does the same, then creates three demo accounts (`Data/DemoAccounts.cs`) and exits. They are listed on the
sign-in page, all with the password `password`: `northside@example.com`, `lakeshore@example.com` and
`summit@example.com`. Without the seed the first visit opens the sign-up page.

The default connection string in `appsettings.json` is `Host=localhost;Database=esignature_dotnet_demo`, which
connects as the current operating system user. Change it with
`dotnet user-secrets set ConnectionStrings:Default "Host=...;Database=...;Username=...;Password=..."`.

The app needs the [webhook](#webhook) to work correctly: without it documents never change their status. On your machine that means running a tunnel.

Uploads are PDF files, up to 10 per request and 50 MB each (`Infrastructure/Uploads.cs`). The DocuSeal API takes
the files base64-encoded inside one JSON request, so an upload at these limits needs well over a gigabyte of
memory; lower the limits for a small server.

Check the formatting with `dotnet format --verify-no-changes` (`.editorconfig`).

To change the database schema, edit the classes in `Models/` and run `dotnet tool restore` once, then
`dotnet ef migrations add <Name>`.

To work on the single-page app itself, also run `API_URL=http://localhost:5000 npm run dev` in `client/`: the
Vite dev server proxies `/api` to that address. `API_URL` can also be set in `client/.env.local`.

### Docker

```sh
cp .env.example .env    # fill in the connection string and the DocuSeal settings
docker build -t esignature-dotnet-demo .
docker run --env-file .env -p 8080:8080 esignature-dotnet-demo    # applies the migrations, then starts on http://localhost:8080
docker run --env-file .env esignature-dotnet-demo seed            # creates the demo accounts
```

The database must be reachable from inside the container. The image is built with `dotnet publish`, which
includes `client/dist`.

Behind a reverse proxy or a tunnel that terminates HTTPS, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` so the
app sees the original scheme and marks its cookies `Secure`.

## Configuration

Settings are read by the ASP.NET Core configuration system: environment variables in production,
[user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) on your machine, so nothing secret
is kept in the project folder.

| Setting | Description |
|---|---|
| `DOCUSEAL_API_KEY` | API key from the DocuSeal console. Used for API calls and to sign the embed tokens (JWT, HS256) on the server |
| `DOCUSEAL_USER_EMAIL` | Email of the DocuSeal user that owns the API key, sent as `user_email` in the builder token |
| `DOCUSEAL_HOST` | DocuSeal domain, see below. Default: `docuseal.com` |
| `DOCUSEAL_WEBHOOK_SECRET` | Optional. Value of the `X-Webhook-Secret` header sent with webhooks |
| `DOCUSEAL_WEBHOOK_HMAC_SECRET` | Optional. Signing secret (`whsec_...`) of the webhook, used to verify the `X-Docuseal-Signature` header |
| `ConnectionStrings:Default` | PostgreSQL connection string. As an environment variable: `ConnectionStrings__Default` |
| `ASPNETCORE_URLS` | Address the server listens on, same as `--urls`. Default: `http://localhost:5000`, and `http://+:8080` in the container |

| Environment | `DOCUSEAL_HOST` | API key |
|---|---|---|
| Global | `docuseal.com` | https://console.docuseal.com/api |
| EU | `docuseal.eu` | https://console.docuseal.eu/api |
| On-Premises | `docuseal.yourdomain.com` | `https://docuseal.yourdomain.com/settings/api` |

The API URL and the embed and form URLs are derived from `DOCUSEAL_HOST` (`Signing/DocusealOptions.cs`). All
DocuSeal calls, the embed tokens and the webhook verification are in `Signing/DocusealService.cs`.

Signing in sets an encrypted, `HttpOnly`, `SameSite=Lax` authentication cookie; the registrations a browser has
made are kept in server-side session state stored in PostgreSQL. The Data Protection keys that encrypt the
cookies are stored in the database too, so sessions survive a restart; they are not encrypted at rest, which a
production app would add with `ProtectKeysWith...`. The session cache creates its own `session_cache` table on
first use.

Antiforgery tokens are not used. Cross-site requests are refused by ASP.NET Core's built-in CSRF protection, which
judges a request by its `Sec-Fetch-Site` header, or by `Origin` when the browser does not send it. The framework
enforces that verdict only where a form is read, so a small middleware in `Program.cs` enforces it for every unsafe
request and answers `403`. Requests with neither header, such as the DocuSeal webhook, pass.

### Webhook

The webhook is required: it is the only way the app learns that a signer opened, started, signed or declined a
document, or that it expired.

In the DocuSeal console add a webhook for the `form.viewed`, `form.started`, `form.completed`, `form.declined` and
`submission.expired` events with the URL `https://your-app.example.com/api/webhooks/docuseal`, then secure it under
**Security** with one or both of:

- **Secret**: a header with the key `X-Webhook-Secret` and the value of `DOCUSEAL_WEBHOOK_SECRET`.
- **HMAC**: copy the signing secret (`whsec_...`) into `DOCUSEAL_WEBHOOK_HMAC_SECRET`. The app then checks the
  `X-Docuseal-Signature` header (`<timestamp>.<HMAC-SHA256 of "<timestamp>.<raw body>">`) and rejects requests
  signed more than 5 minutes ago. See [Use webhooks](https://www.docuseal.com/resources/use-webhooks).

Each secret that is set is verified. Both are optional: webhooks only change records matched by the random
`external_id` the app assigns to each submitter, which isn't guessable, but setting a secret is still recommended.

## API

The single-page app talks to the server through one typed client, `client/src/api/client.ts`, built on
[`openapi-fetch`](https://openapi-ts.dev/openapi-fetch/). The request and response types are in
`client/src/api/schema.d.ts`; update them together with the server when an endpoint changes.

## Documentation

- [Embedded form builder](https://www.docuseal.com/docs/embedded/builder/react)
- [Embedded signing form](https://www.docuseal.com/docs/embedded/form/react)
- [API reference](https://www.docuseal.com/docs/api?lang=csharp)
- [All documentation](https://www.docuseal.com/docs)

## License

[MIT](LICENSE)
