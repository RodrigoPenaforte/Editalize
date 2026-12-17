using Editalize.Modules.Concursos.Domain;
using Editalize.Modules.Concursos.Infrastructure.Catalog;

namespace Editalize.Modules.Tests;

public class CatalogParserTests
{
    private const string Radar = """
        orgao,orgao_sigla,esfera,uf,cidade,banca,numero_edital,ano,status,vagas_total,salario_min,salario_max,escolaridade_min,inscricao_inicio,inscricao_fim,taxa,data_prova,edital_url,url
        Polícia Federal,PF,federal,DF,Brasília,Cebraspe,01/2026,2026,encerrado,100,5000.50,8000.00,superior,2026-01-10,2026-02-01,120.00,2026-03-15,https://exemplo.test/edital,https://radardeconcurso.com.br/exemplo
        "Órgão, com vírgula",,estadual,CE,Fortaleza,FGV,,2025,previsto,,,,,,2026-12-20,,,
        """;

    private const string Vagalix = """
        {
          "licenca": "CC BY 4.0",
          "data_referencia": "2026-12-17",
          "concursos": [
            {
              "slug": "policia-federal-df-2026",
              "url": "https://www.vagalix.com.br/exemplo",
              "orgao": "Polícia Federal",
              "esfera": "federal",
              "uf": "DF",
              "cidade": "Brasília",
              "banca": "Cebraspe",
              "vagas": null,
              "cadastro_reserva": true,
              "salario_min": null,
              "salario_max": 9000.25,
              "taxa_min": 110.5,
              "taxa_max": 110.5,
              "niveis": "superior",
              "inscricao_inicio": "2026-12-01",
              "inscricao_fim": "2026-12-20",
              "prova": "",
              "edital_url": "https://exemplo.test/vagalix",
              "conferido_em": "2026-12-17"
            }
          ]
        }
        """;

    [Fact]
    public void Radar_csv_reads_quotes_dates_money_and_empty_fields()
    {
        var rows = CatalogParsers.ParseRadar(Radar, DateTimeOffset.Parse("2026-12-17T12:00:00Z"));

        Assert.Equal(2, rows.Count);
        var first = rows[0];
        Assert.Equal(CatalogSources.Radar, first.SourceCode);
        Assert.Equal("PF", first.Acronym);
        Assert.Equal(new DateOnly(2026, 1, 10), first.RegistrationStart);
        Assert.Equal(5000.50m, first.SalaryMin);
        Assert.Equal(120.00m, first.FeeMin);
        Assert.Equal("Superior", first.Education);
        Assert.Equal(CatalogSituation.Closed, first.StatusHint);
        Assert.Equal(CatalogSources.License, first.License);
        Assert.Contains("01/2026", first.SourceKey, StringComparison.Ordinal);

        var second = rows[1];
        Assert.Equal("Órgão, com vírgula", second.Institution);
        Assert.Null(second.Vacancies);
        Assert.Null(second.SalaryMin);
        Assert.Null(second.NoticeNumber);
        Assert.Equal(CatalogSituation.Expected, second.StatusHint);
        Assert.Equal("CE", second.State);
        Assert.Equal(BrazilianRegion.Northeast, BrazilianRegion.FromState(second.State));
    }

    [Fact]
    public void Vagalix_json_keeps_the_slug_and_does_not_invent_missing_numbers()
    {
        var rows = CatalogParsers.ParseVagalix(Vagalix, DateTimeOffset.Parse("2026-12-17T12:00:00Z"));

        var item = Assert.Single(rows);
        Assert.Equal("policia-federal-df-2026", item.SourceKey);
        Assert.Equal(CatalogSources.Vagalix, item.SourceCode);
        Assert.Null(item.Vacancies);
        Assert.Null(item.SalaryMin);
        Assert.Equal(9000.25m, item.SalaryMax);
        Assert.Equal(2026, item.Year);
        Assert.Equal(new DateTime(2026, 12, 17), item.CheckedAt?.UtcDateTime.Date);
        Assert.True(item.ReserveList);
        Assert.Null(item.ExamDate);
        Assert.Null(BrazilianRegion.FromState("BR"));
    }

    [Fact]
    public void Folded_text_ignores_accents_and_case()
    {
        Assert.Equal("policia federal", CatalogText.Fold("  Polícia   FEDERAL "));
    }
}
