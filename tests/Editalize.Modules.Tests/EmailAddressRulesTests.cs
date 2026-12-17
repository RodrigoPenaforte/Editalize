using Editalize.Modules.Identity.Application;
using Editalize.Modules.Identity.Infrastructure.Email;
using Microsoft.Extensions.Logging.Abstractions;

namespace Editalize.Modules.Tests;

public class EmailAddressRulesTests
{
    [Fact]
    public void Production_blocks_disposable_and_test_domains_even_when_the_switch_is_on()
    {
        var rules = EmailAddressRules.ForEnvironment(production: true, allowTestAddressesConfigured: true, new FixedDomains("mailinator.com"));

        Assert.True(rules.RequireConfirmedEmail);
        Assert.False(rules.AllowTestAddresses);
        Assert.Equal(EmailAddressRules.RejectedProviderMessage, rules.Rejection("pessoa@mailinator.com"));
        Assert.Equal(EmailAddressRules.RejectedProviderMessage, rules.Rejection("pessoa@editalize.test"));
        Assert.Null(rules.Rejection("Rodrigo.penaforte550@gmail.com"));
        Assert.Null(rules.Rejection("Rodrigo.penaforte550+editalize@gmail.com"));
    }

    [Fact]
    public void Development_allows_a_test_domain_and_still_blocks_a_disposable_provider()
    {
        var allowed = EmailAddressRules.ForEnvironment(production: false, allowTestAddressesConfigured: true, new FixedDomains("mailinator.com"));
        var closed = EmailAddressRules.ForEnvironment(production: false, allowTestAddressesConfigured: false, new FixedDomains("mailinator.com"));

        Assert.False(allowed.RequireConfirmedEmail);
        Assert.Null(allowed.Rejection("pessoa@editalize.test"));
        Assert.Null(allowed.Rejection("pessoa@localhost"));
        Assert.Equal(EmailAddressRules.RejectedProviderMessage, allowed.Rejection("pessoa@mailinator.com"));
        Assert.Equal(EmailAddressRules.RejectedProviderMessage, closed.Rejection("pessoa@editalize.test"));
    }

    [Fact]
    public void Built_in_list_blocks_known_disposable_hosts_and_keeps_permanent_providers()
    {
        var list = DisposableDomainList.Load(new EmailOptions(), NullLogger<DisposableDomainList>.Instance);

        Assert.True(list.Matches("mailinator.com"));
        Assert.True(list.Matches("aluno.mailinator.com"));
        Assert.True(list.Matches("yopmail.com"));
        Assert.True(list.Matches("guerrillamail.com"));
        Assert.False(list.Matches("gmail.com"));
        Assert.False(list.Matches("outlook.com"));
        Assert.False(list.Matches("hotmail.com"));
        Assert.False(list.Matches("icloud.com"));
        Assert.False(list.Matches("proton.me"));
        Assert.False(list.Matches("yahoo.com"));
        Assert.False(list.Matches("uol.com.br"));
    }

    [Fact]
    public void Extra_file_and_comments_extend_the_list_without_replacing_it()
    {
        var path = Path.Combine(Path.GetTempPath(), $"editalize-domains-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, "# comentario\n\ndescartavel.exemplo\nnao e dominio\n");
        try
        {
            var list = DisposableDomainList.Load(
                new EmailOptions
                {
                    DisposableDomainsFile = path,
                    AdditionalDisposableDomains = ["outro.descartavel"]
                },
                NullLogger<DisposableDomainList>.Instance);

            Assert.True(list.Matches("descartavel.exemplo"));
            Assert.True(list.Matches("outro.descartavel"));
            Assert.True(list.Matches("mailinator.com"));
            Assert.False(list.Matches("gmail.com"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class FixedDomains(params string[] domains) : IDisposableDomainList
    {
        private readonly HashSet<string> _domains = new(domains, StringComparer.OrdinalIgnoreCase);

        public bool Matches(string host)
        {
            return _domains.Contains(host);
        }
    }
}
