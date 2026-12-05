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

The app needs the [webhook](#webhook) to work correctly: without it documents never change their status. On your machine that means running a tunnel.

Seeding creates three demo accounts (password `password`).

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
| `ConnectionStrings:Default` | PostgreSQL connection string. Default: `Host=localhost;Database=esignature_dotnet_demo`. As an environment variable: `ConnectionStrings__Default` |

| Environment | `DOCUSEAL_HOST` | API key |
|---|---|---|
| Global | `docuseal.com` | https://console.docuseal.com/api |
| EU | `docuseal.eu` | https://console.docuseal.eu/api |
| On-Premises | `docuseal.yourdomain.com` | `https://docuseal.yourdomain.com/settings/api` |

The API URL and the embed and form URLs are derived from `DOCUSEAL_HOST` (`Signing/DocusealOptions.cs`).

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

## Documentation

- [Embedded form builder](https://www.docuseal.com/docs/embedded/builder/react)
- [Embedded signing form](https://www.docuseal.com/docs/embedded/form/react)
- [API reference](https://www.docuseal.com/docs/api?lang=csharp)
- [All documentation](https://www.docuseal.com/docs)

## License

[MIT](LICENSE)
