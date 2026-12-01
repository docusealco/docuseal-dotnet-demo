namespace EsignatureDemo.Signing;

public class DocusealOptions
{
    private static readonly string[] CloudHosts = ["docuseal.com", "docuseal.eu"];

    [ConfigurationKeyName("DOCUSEAL_API_KEY")]
    public string ApiKey { get; set; } = "";

    [ConfigurationKeyName("DOCUSEAL_USER_EMAIL")]
    public string UserEmail { get; set; } = "";

    [ConfigurationKeyName("DOCUSEAL_HOST")]
    public string Host { get; set; } = "docuseal.com";

    [ConfigurationKeyName("DOCUSEAL_WEBHOOK_SECRET")]
    public string WebhookSecret { get; set; } = "";

    [ConfigurationKeyName("DOCUSEAL_WEBHOOK_HMAC_SECRET")]
    public string WebhookHmacSecret { get; set; } = "";

    public bool IsConfigured => ApiKey != "" && UserEmail != "";
    public bool IsCloud => CloudHosts.Contains(Host);
    public string ApiUrl => IsCloud ? $"https://api.{Host}" : $"https://{Host}/api";
    public string EmbedHost => IsCloud ? $"cdn.{Host}" : Host;
    public string FormUrl => $"https://{Host}/s";
    public string TemplateFormUrl => $"https://{Host}/d";

    // A bare host name, optionally with a port: a scheme or a path would silently produce broken URLs.
    public bool HasValidHost =>
        Uri.TryCreate($"https://{Host}", UriKind.Absolute, out var uri) && string.Equals(uri.Authority, Host, StringComparison.OrdinalIgnoreCase);
}