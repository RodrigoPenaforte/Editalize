using System.Reflection;
using Editalize.Modules.Identity.Application;
using Microsoft.Extensions.Logging;

namespace Editalize.Modules.Identity.Infrastructure.Email;

public sealed class DisposableDomainList : IDisposableDomainList
{
    private readonly HashSet<string> _domains;

    private DisposableDomainList(IEnumerable<string> domains)
    {
        _domains = new HashSet<string>(domains, StringComparer.OrdinalIgnoreCase);
    }

    public bool Matches(string host)
    {
        var domain = host.Trim().TrimEnd('.').ToLowerInvariant();
        while (domain.Contains('.'))
        {
            if (_domains.Contains(domain))
            {
                return true;
            }

            domain = domain[(domain.IndexOf('.') + 1)..];
        }

        return false;
    }

    public static DisposableDomainList Load(EmailOptions options, ILogger logger)
    {
        var domains = new List<string>();
        domains.AddRange(ReadLines(ReadEmbedded()));
        if (!string.IsNullOrWhiteSpace(options.DisposableDomainsFile))
        {
            domains.AddRange(ReadOptionalFile(options.DisposableDomainsFile, logger));
        }

        if (options.AdditionalDisposableDomains is { Length: > 0 })
        {
            domains.AddRange(options.AdditionalDisposableDomains);
        }

        return new DisposableDomainList(domains);
    }

    private static string ReadEmbedded()
    {
        var assembly = typeof(DisposableDomainList).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith(".disposable-domains.txt", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("Lista de domínios descartáveis ausente.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static IEnumerable<string> ReadOptionalFile(string path, ILogger logger)
    {
        try
        {
            return ReadLines(File.ReadAllText(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Não foi possível ler a lista extra de domínios descartáveis. A lista embutida continua valendo.");
            return [];
        }
    }

    public static IEnumerable<string> ReadLines(string content)
    {
        foreach (var raw in content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim().TrimEnd('.').ToLowerInvariant();
            var comment = line.IndexOf('#');
            if (comment >= 0)
            {
                line = line[..comment].Trim();
            }

            if (line.Length == 0 || line.Contains(' ') || line.Contains('@') || line.Contains('/') || !line.Contains('.'))
            {
                continue;
            }

            yield return line;
        }
    }
}
