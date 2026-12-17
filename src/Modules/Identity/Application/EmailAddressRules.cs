namespace Editalize.Modules.Identity.Application;

public sealed class EmailAddressRules
{
    public const string RejectedProviderMessage = "Esse provedor de e-mail não pode ser usado. Use um e-mail permanente.";

    private readonly IDisposableDomainList _disposableDomains;

    public EmailAddressRules(bool allowTestAddresses, bool requireConfirmedEmail, IDisposableDomainList disposableDomains)
    {
        AllowTestAddresses = allowTestAddresses;
        RequireConfirmedEmail = requireConfirmedEmail;
        _disposableDomains = disposableDomains;
    }

    public bool AllowTestAddresses { get; }

    public bool RequireConfirmedEmail { get; }

    public static EmailAddressRules ForEnvironment(bool production, bool allowTestAddressesConfigured, IDisposableDomainList disposableDomains)
    {
        return new EmailAddressRules(
            allowTestAddresses: !production && allowTestAddressesConfigured,
            requireConfirmedEmail: production,
            disposableDomains);
    }

    public string? Rejection(string email)
    {
        if (!TryGetHost(email, out var host))
        {
            return null;
        }

        if (IsTestHost(host))
        {
            return AllowTestAddresses ? null : RejectedProviderMessage;
        }

        return _disposableDomains.Matches(host) ? RejectedProviderMessage : null;
    }

    public static bool TryGetHost(string email, out string host)
    {
        host = "";
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var trimmed = email.Trim();
        var at = trimmed.LastIndexOf('@');
        if (at <= 0 || at >= trimmed.Length - 1)
        {
            return false;
        }

        host = trimmed[(at + 1)..].Trim().TrimEnd('.');
        return host.Length > 0 && !host.Contains(' ') && !host.Contains('@');
    }

    public static bool IsTestHost(string host)
    {
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return host.EndsWith(".test", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".example", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host.Equals("example.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("example.org", StringComparison.OrdinalIgnoreCase)
            || host.Equals("example.net", StringComparison.OrdinalIgnoreCase);
    }
}
