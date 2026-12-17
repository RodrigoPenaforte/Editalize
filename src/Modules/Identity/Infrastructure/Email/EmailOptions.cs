namespace Editalize.Modules.Identity.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string Provider { get; set; } = "Brevo";

    public string FromName { get; set; } = "Editalize";

    public string FromAddress { get; set; } = "";

    public string CapturePath { get; set; } = "";

    public bool AllowTestAddresses { get; set; }

    public string DisposableDomainsFile { get; set; } = "";

    public string[] AdditionalDisposableDomains { get; set; } = [];

    public MailpitOptions Mailpit { get; set; } = new();

    public BrevoOptions Brevo { get; set; } = new();
}

public sealed class MailpitOptions
{
    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 1025;
}

public sealed class BrevoOptions
{
    public string BaseUrl { get; set; } = "https://api.brevo.com";

    public string ApiKey { get; set; } = "";
}
