using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Editalize.Modules.Concursos.Application;
using Editalize.Modules.Concursos.Infrastructure.Catalog;
using Editalize.Modules.Concursos.Infrastructure.Persistence;
using Editalize.Modules.Subscription.Domain;
using Editalize.Modules.Subscription.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Editalize.Api.Tests;

[Collection("database")]
public class CatalogEndpointTests
{
    private const string Password = "Senha-123";
    private readonly AuthApiFactory _factory;

    public CatalogEndpointTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Anonymous_catalog_is_rejected()
    {
        using var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/catalogo/oportunidades")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/catalogo/oportunidades/" + Guid.NewGuid() + "/adicionar", null)).StatusCode);
    }

    [RequiresSql]
    public async Task Import_merges_sources_and_keeps_values_when_a_later_file_is_empty()
    {
        var token = Token();
        var institution = $"Polícia {token}";
        var radar = RadarRow(institution, "PF", "DF", "Brasília", "Cebraspe", "01/2026", "2026", "encerrado", "100", "5000.50", "8000.00", "2026-01-01", "2026-02-01");
        var vagalix = VagalixRow($"{token}-slug", institution, "DF", "Brasília", "Cebraspe", "2026-12-01", "2026-12-20");

        var first = await ImportAsync(CatalogSources.Radar, radar);
        var second = await ImportAsync(CatalogSources.Vagalix, vagalix);
        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ConcursosDbContext>();
        var rows = await db.Opportunities.Include(item => item.Sources).Where(item => item.Institution == institution).ToListAsync();
        var opportunity = Assert.Single(rows);
        Assert.Equal(2, opportunity.Sources.Count);
        Assert.Contains(opportunity.Sources, item => item.SourceCode == CatalogSources.Radar && item.License == CatalogSources.License);
        Assert.Contains(opportunity.Sources, item => item.SourceKey == $"{token}-slug");
        Assert.Equal(5000.50m, opportunity.SalaryMin);

        var emptied = RadarRow(institution, "PF", "DF", "Brasília", "Cebraspe", "01/2026", "2026", "encerrado", "", "", "8000.00", "2026-01-01", "2026-02-01");
        var updated = await ImportAsync(CatalogSources.Radar, emptied);
        Assert.True(updated.Succeeded);
        db.ChangeTracker.Clear();
        var kept = await db.Opportunities.SingleAsync(item => item.Id == opportunity.Id);
        Assert.Equal(5000.50m, kept.SalaryMin);
        Assert.Equal(100, kept.Vacancies);

        var omitted = RadarRow($"Outro {token}", "", "SP", "Campinas", "FGV", "02/2026", "2026", "previsto", "3", "", "", "2027-01-01", "2027-01-20");
        Assert.True((await ImportAsync(CatalogSources.Radar, omitted)).Succeeded);
        Assert.Equal(1, await db.Opportunities.CountAsync(item => item.Institution == institution));
    }

    [RequiresSql]
    public async Task Different_notice_numbers_are_not_merged()
    {
        var token = Token();
        var institution = $"Prefeitura {token}";
        var csv = string.Join('\n',
            Header(),
            Data(institution, "", "CE", "Fortaleza", "FGV", "01/2026", "2026", "previsto", "10", "", "", "2027-03-01", "2027-03-10"),
            Data(institution, "", "CE", "Fortaleza", "FGV", "02/2026", "2026", "previsto", "4", "", "", "2027-04-01", "2027-04-10"));

        Assert.True((await ImportAsync(CatalogSources.Radar, csv)).Succeeded);
        using var scope = _factory.Services.CreateScope();
        var count = await scope.ServiceProvider.GetRequiredService<ConcursosDbContext>().Opportunities.CountAsync(item => item.Institution == institution);
        Assert.Equal(2, count);
    }

    [RequiresSql]
    public async Task Failed_download_keeps_the_imported_rows()
    {
        var token = Token();
        var institution = $"Banco {token}";
        Assert.True((await ImportAsync(CatalogSources.Radar, RadarRow(institution, "BB", "SP", "São Paulo", "Cesgranrio", "9/2026", "2026", "encerrado", "20", "3000.00", "", "2020-01-01", "2020-01-20"))).Succeeded);

        using var broken = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddHttpClient("catalog").ConfigurePrimaryHttpMessageHandler(() => new FailingCatalogHandler());
            });
        });
        using var scope = broken.Services.CreateScope();
        var failed = await scope.ServiceProvider.GetRequiredService<IOpportunityImport>().ImportConfiguredAsync(CatalogSources.Radar, CancellationToken.None);
        Assert.False(failed.Succeeded);

        using var check = _factory.Services.CreateScope();
        var stillThere = await check.ServiceProvider.GetRequiredService<ConcursosDbContext>().Opportunities.AnyAsync(item => item.Institution == institution);
        Assert.True(stillThere);
        Assert.False((await ImportAsync(CatalogSources.Vagalix, "{")).Succeeded);
        using var after = _factory.Services.CreateScope();
        Assert.True(await after.ServiceProvider.GetRequiredService<ConcursosDbContext>().Opportunities.AnyAsync(item => item.Institution == institution));
    }

    [RequiresSql]
    public async Task Search_filters_accents_place_board_year_and_pages()
    {
        var token = Token();
        var federal = $"Polícia {token}";
        var city = $"Fortaleza {token}";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        string Day(int offset) => today.AddDays(offset).ToString("yyyy-MM-dd");
        var csv = string.Join('\n',
            Header(),
            Data(federal, "PF", "DF", "Brasília", "Cebraspe", "11/2026", "2026", "encerrado", "8", "1000.00", "", Day(-40), Day(-10)),
            Data($"Civil {token}", $"Sig{token}", "CE", city, $"Banca{token}", "12/2025", "2025", "previsto", "2", "", "", Day(30), Day(40)),
            Data($"Rodoviária {token}", "PRF", "SP", "Campinas", "Vunesp", "13/2024", "2024", "encerrado", "6", "", "", Day(-50), Day(-20)),
            Data($"Aberto {token}", "", "RJ", "Rio de Janeiro", "FCC", "14/2026", "2026", "aberto", "1", "", "", Day(-2), Day(10)));
        Assert.True((await ImportAsync(CatalogSources.Radar, csv)).Succeeded);

        using var client = await AuthorizedClientAsync();
        await LoginAsync(client, UniqueEmail());

        var byName = await SearchAsync(client, $"q={Uri.EscapeDataString("policia " + token)}");
        Assert.Equal(1, byName.GetProperty("total").GetInt32());
        Assert.Equal(federal, byName.GetProperty("items")[0].GetProperty("institution").GetString());

        var byAcronym = await SearchAsync(client, "q=sig" + token);
        Assert.Contains(token, byAcronym.GetProperty("items")[0].GetProperty("institution").GetString());

        var byBoard = await SearchAsync(client, "q=banca" + token);
        Assert.Equal(1, byBoard.GetProperty("total").GetInt32());
        var byBoardFilter = await SearchAsync(client, "board=Cebraspe&q=" + token);
        Assert.Equal(1, byBoardFilter.GetProperty("total").GetInt32());

        var byCity = await SearchAsync(client, "q=" + Uri.EscapeDataString(city));
        Assert.Equal(1, byCity.GetProperty("total").GetInt32());

        var byYear = await SearchAsync(client, "year=2025&q=" + token);
        Assert.Equal(1, byYear.GetProperty("total").GetInt32());

        var byState = await SearchAsync(client, "uf=CE&q=" + token);
        Assert.Equal(1, byState.GetProperty("total").GetInt32());
        Assert.Equal("Nordeste", byState.GetProperty("items")[0].GetProperty("region").GetString());

        var byRegion = await SearchAsync(client, "region=Sudeste&q=" + token);
        Assert.Equal(2, byRegion.GetProperty("total").GetInt32());

        var closed = await SearchAsync(client, "situation=Closed&q=" + token);
        Assert.Equal(2, closed.GetProperty("total").GetInt32());
        var open = await SearchAsync(client, "situation=Open&q=" + token);
        Assert.Equal(1, open.GetProperty("total").GetInt32());
        var expected = await SearchAsync(client, "situation=Expected&q=" + token);
        Assert.Equal(1, expected.GetProperty("total").GetInt32());

        var none = await SearchAsync(client, "q=zzzz-sem-correspondencia-" + token);
        Assert.Equal(0, none.GetProperty("total").GetInt32());
        Assert.Equal(0, none.GetProperty("items").GetArrayLength());

        var page = await SearchAsync(client, "q=" + token + "&page=1&pageSize=2");
        Assert.Equal(4, page.GetProperty("total").GetInt32());
        Assert.Equal(2, page.GetProperty("items").GetArrayLength());
        var next = await SearchAsync(client, "q=" + token + "&page=2&pageSize=2");
        Assert.Equal(2, next.GetProperty("items").GetArrayLength());

        var filters = await client.GetFromJsonAsync<JsonElement>("/api/catalogo/filtros");
        Assert.Contains("Cebraspe", filters.GetProperty("boards").EnumerateArray().Select(item => item.GetString()));
        Assert.Contains(2026, filters.GetProperty("years").EnumerateArray().Select(item => item.GetInt32()));
    }

    [RequiresSql]
    public async Task Students_add_the_same_catalog_contest_once_each_and_respect_the_plan()
    {
        var token = Token();
        var institution = $"INSS {token}";
        Assert.True((await ImportAsync(CatalogSources.Radar, RadarRow(institution, "INSS", "DF", "Brasília", "Cebraspe", "15/2026", "2026", "encerrado", "30", "", "", "2020-01-01", "2020-01-10"))).Succeeded);
        Guid opportunityId;
        using (var scope = _factory.Services.CreateScope())
        {
            opportunityId = await scope.ServiceProvider.GetRequiredService<ConcursosDbContext>().Opportunities.Where(item => item.Institution == institution).Select(item => item.Id).SingleAsync();
        }

        using var first = await AuthorizedClientAsync();
        using var second = await AuthorizedClientAsync();
        await LoginAsync(first, UniqueEmail());
        await LoginAsync(second, UniqueEmail());

        var added = await first.PostAsync($"/api/catalogo/oportunidades/{opportunityId}/adicionar", null);
        var addedBody = await added.Content.ReadFromJsonAsync<JsonElement>();
        var contestId = addedBody.GetProperty("contest").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        Assert.False(addedBody.GetProperty("alreadyAdded").GetBoolean());
        Assert.Null(addedBody.GetProperty("contest").GetProperty("role").GetString());

        var duplicate = await first.PostAsync($"/api/catalogo/oportunidades/{opportunityId}/adicionar", null);
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.True((await duplicate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("alreadyAdded").GetBoolean());

        var other = await second.PostAsync($"/api/catalogo/oportunidades/{opportunityId}/adicionar", null);
        Assert.Equal(HttpStatusCode.Created, other.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await second.GetAsync($"/api/concursos/{contestId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync($"/api/concursos/{contestId}")).StatusCode);

        using var plansScope = _factory.Services.CreateScope();
        var plans = plansScope.ServiceProvider.GetRequiredService<SubscriptionDbContext>();
        var plan = await plans.Plans.SingleAsync(item => item.Code == UserPlan.FreeCode);
        plan.ContestLimit = 1;
        await plans.SaveChangesAsync();
        try
        {
            using var limited = await AuthorizedClientAsync();
            await LoginAsync(limited, UniqueEmail());
            await limited.PostAsJsonAsync("/api/concursos", new { name = "Já ocupado", situation = "Preparing" });
            var blocked = await limited.PostAsync($"/api/catalogo/oportunidades/{opportunityId}/adicionar", null);
            Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
            Assert.Contains("plano", await blocked.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            plans.ChangeTracker.Clear();
            var current = await plans.Plans.SingleAsync(item => item.Code == UserPlan.FreeCode);
            current.ContestLimit = null;
            await plans.SaveChangesAsync();
        }
    }

    private async Task<ImportReport> ImportAsync(string source, string content)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IOpportunityImport>().ImportContentAsync(source, content, CancellationToken.None);
    }

    private async Task<HttpClient> AuthorizedClientAsync()
    {
        var client = _factory.CreateBrowserClient();
        await client.GetAsync("/api/auth/antiforgery");
        return client;
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        var registered = await client.PostAsJsonAsync("/api/auth/register", new { name = "Estudante", email, password = Password, passwordConfirmation = Password });
        Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
        var logged = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, logged.StatusCode);
    }

    private static async Task<JsonElement> SearchAsync(HttpClient client, string query)
    {
        return (await client.GetFromJsonAsync<JsonElement>("/api/catalogo/oportunidades?" + query))!;
    }

    private static string UniqueEmail() => $"pessoa-{Guid.NewGuid():N}@editalize.test";

    private static string Token() => Guid.NewGuid().ToString("N")[..8];

    private static string Header() => "orgao,orgao_sigla,esfera,uf,cidade,banca,numero_edital,ano,status,vagas_total,salario_min,salario_max,escolaridade_min,inscricao_inicio,inscricao_fim,taxa,data_prova,edital_url,url";

    private static string RadarRow(string institution, string acronym, string uf, string city, string board, string notice, string year, string status, string vacancies, string salaryMin, string salaryMax, string start, string end)
    {
        return Header() + "\n" + Data(institution, acronym, uf, city, board, notice, year, status, vacancies, salaryMin, salaryMax, start, end);
    }

    private static string Data(string institution, string acronym, string uf, string city, string board, string notice, string year, string status, string vacancies, string salaryMin, string salaryMax, string start, string end)
    {
        return $"{institution},{acronym},federal,{uf},{city},{board},{notice},{year},{status},{vacancies},{salaryMin},{salaryMax},superior,{start},{end},10.00,2026-08-01,https://exemplo.test/edital,https://radardeconcurso.com.br/{notice}";
    }

    private static string VagalixRow(string slug, string institution, string uf, string city, string board, string start, string end)
    {
        return $$"""
            {"concursos":[{"slug":"{{slug}}","url":"https://www.vagalix.com.br/{{slug}}","orgao":"{{institution}}","esfera":"federal","uf":"{{uf}}","cidade":"{{city}}","banca":"{{board}}","vagas":null,"cadastro_reserva":false,"salario_min":null,"salario_max":null,"taxa_min":null,"taxa_max":null,"niveis":"","inscricao_inicio":"{{start}}","inscricao_fim":"{{end}}","prova":null,"edital_url":"https://exemplo.test/v","conferido_em":"2026-12-17"}]}
            """;
    }

    private sealed class FailingCatalogHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}
