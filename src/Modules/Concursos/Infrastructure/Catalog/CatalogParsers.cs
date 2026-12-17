using System.Globalization;
using System.Text.Json;
using Editalize.Modules.Concursos.Domain;

namespace Editalize.Modules.Concursos.Infrastructure.Catalog;

public static class CatalogSources
{
    public const string Radar = "Radar";
    public const string Vagalix = "Vagalix";
    public const string License = "CC BY 4.0";
    public const string RadarHome = "https://radardeconcurso.com.br/dados";
    public const string VagalixHome = "https://www.vagalix.com.br/dados/";
    public const string RadarHost = "radardeconcurso.com.br";
    public const string VagalixHost = "www.vagalix.com.br";
}

public static class CatalogParsers
{
    public static IReadOnlyList<SourceSnapshot> ParseRadar(string csv, DateTimeOffset collectedAt)
    {
        var rows = ReadCsv(csv);
        if (rows.Count == 0)
        {
            return [];
        }

        var header = rows[0];
        var index = header.Select((name, position) => (name, position)).ToDictionary(item => item.name, item => item.position, StringComparer.Ordinal);
        var snapshots = new List<SourceSnapshot>();
        for (var row = 1; row < rows.Count; row++)
        {
            var values = rows[row];
            string Field(string name)
            {
                return index.TryGetValue(name, out var position) && position < values.Count ? values[position] : "";
            }

            var institution = CatalogText.Clean(Field("orgao"));
            if (institution is null)
            {
                continue;
            }

            var notice = CatalogText.Clean(Field("numero_edital"));
            var registrationStart = Date(Field("inscricao_inicio"));
            var examDate = Date(Field("data_prova"));
            var year = Integer(Field("ano")) ?? registrationStart?.Year ?? examDate?.Year;
            var state = CatalogText.Clean(Field("uf"))?.ToUpperInvariant();
            var board = CatalogText.Clean(Field("banca"));
            var city = CatalogText.Clean(Field("cidade"));
            var key = string.Join('|', CatalogText.Fold(institution), CatalogText.Fold(notice), year?.ToString(CultureInfo.InvariantCulture) ?? "", CatalogText.Fold(state), CatalogText.Fold(board), CatalogText.Fold(city));
            var fee = Decimal(Field("taxa"));
            snapshots.Add(new SourceSnapshot(
                CatalogSources.Radar,
                key,
                institution,
                CatalogText.Clean(Field("orgao_sigla")),
                CatalogText.Clean(Field("esfera")),
                state,
                city,
                board,
                notice,
                year,
                CatalogSituation.Hint(Field("status")),
                Integer(Field("vagas_total")),
                null,
                Decimal(Field("salario_min")),
                Decimal(Field("salario_max")),
                fee,
                fee,
                CatalogText.Education(Field("escolaridade_min")),
                registrationStart,
                Date(Field("inscricao_fim")),
                examDate,
                CatalogText.Clean(Field("edital_url")),
                CatalogText.Clean(Field("url")),
                CatalogSources.RadarHome,
                CatalogSources.License,
                null,
                collectedAt));
        }

        return snapshots;
    }

    public static IReadOnlyList<SourceSnapshot> ParseVagalix(string json, DateTimeOffset collectedAt)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("concursos", out var contests) || contests.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var snapshots = new List<SourceSnapshot>();
        foreach (var item in contests.EnumerateArray())
        {
            var institution = CatalogText.Clean(Text(item, "orgao"));
            var slug = CatalogText.Clean(Text(item, "slug"));
            if (institution is null || slug is null)
            {
                continue;
            }

            var feeMin = Decimal(Text(item, "taxa_min"));
            var feeMax = Decimal(Text(item, "taxa_max"));
            var registrationStart = Date(Text(item, "inscricao_inicio"));
            var examDate = Date(Text(item, "prova"));
            snapshots.Add(new SourceSnapshot(
                CatalogSources.Vagalix,
                slug,
                institution,
                null,
                CatalogText.Clean(Text(item, "esfera")),
                CatalogText.Clean(Text(item, "uf"))?.ToUpperInvariant(),
                CatalogText.Clean(Text(item, "cidade")),
                CatalogText.Clean(Text(item, "banca")),
                null,
                registrationStart?.Year ?? examDate?.Year,
                CatalogSituation.Open,
                Integer(Text(item, "vagas")),
                Bool(item, "cadastro_reserva"),
                Decimal(Text(item, "salario_min")),
                Decimal(Text(item, "salario_max")),
                feeMin,
                feeMax,
                CatalogText.Education(Text(item, "niveis")),
                registrationStart,
                Date(Text(item, "inscricao_fim")),
                examDate,
                CatalogText.Clean(Text(item, "edital_url")),
                CatalogText.Clean(Text(item, "url")),
                CatalogSources.VagalixHome,
                CatalogSources.License,
                DateTime(Text(item, "conferido_em")),
                collectedAt));
        }

        return snapshots;
    }

    public static List<List<string>> ReadCsv(string csv)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new System.Text.StringBuilder();
        var quoted = false;
        for (var index = 0; index < csv.Length; index++)
        {
            var character = csv[index];
            if (quoted)
            {
                if (character == '"')
                {
                    if (index + 1 < csv.Length && csv[index + 1] == '"')
                    {
                        field.Append('"');
                        index++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else
                {
                    field.Append(character);
                }

                continue;
            }

            switch (character)
            {
                case '"':
                    quoted = true;
                    break;
                case ',':
                    row.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    row.Add(field.ToString());
                    field.Clear();
                    if (row.Any(value => value.Length > 0))
                    {
                        rows.Add(row);
                    }

                    row = [];
                    break;
                default:
                    field.Append(character);
                    break;
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            if (row.Any(value => value.Length > 0))
            {
                rows.Add(row);
            }
        }

        return rows;
    }

    private static string Text(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var property) || property.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return "";
        }

        return property.ValueKind == JsonValueKind.String ? property.GetString() ?? "" : property.ToString();
    }

    private static int? Integer(string value)
    {
        return int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number >= 0 ? number : null;
    }

    private static decimal? Decimal(string value)
    {
        return decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var number) && number >= 0 ? number : null;
    }

    private static DateOnly? Date(string value)
    {
        return DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    }

    private static DateTimeOffset? DateTime(string value)
    {
        var date = Date(value);
        return date is null ? null : new DateTimeOffset(date.Value, TimeOnly.MinValue, TimeSpan.Zero);
    }

    private static bool? Bool(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var property) || property.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }
}
