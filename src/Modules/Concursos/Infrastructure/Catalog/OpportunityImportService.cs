using System.Net;
using Editalize.Modules.Concursos.Application;
using Editalize.Modules.Concursos.Domain;
using Editalize.Modules.Concursos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Editalize.Modules.Concursos.Infrastructure.Catalog;

public sealed class CatalogOptions
{
    public const string SectionName = "Catalog";

    public int SyncHourLocal { get; set; } = 4;

    public CatalogSourceOptions Radar { get; set; } = new()
    {
        Url = "https://radardeconcurso.com.br/dados/concursos.csv",
        Host = CatalogSources.RadarHost
    };

    public CatalogSourceOptions Vagalix { get; set; } = new()
    {
        Url = "https://www.vagalix.com.br/dados/concursos-abertos.json",
        Host = CatalogSources.VagalixHost
    };
}

public sealed class CatalogSourceOptions
{
    public string Url { get; set; } = "";

    public string Host { get; set; } = "";
}

public sealed class OpportunityImportService : IOpportunityImport
{
    public const int MaximumBytes = 20 * 1024 * 1024;

    private readonly ConcursosDbContext _db;
    private readonly IHttpClientFactory _http;
    private readonly CatalogOptions _options;
    private readonly TimeProvider _time;

    public OpportunityImportService(ConcursosDbContext db, IHttpClientFactory http, IOptions<CatalogOptions> options, TimeProvider time)
    {
        _db = db;
        _http = http;
        _options = options.Value;
        _time = time;
    }

    public async Task<IReadOnlyList<ImportReport>> ImportConfiguredAsync(CancellationToken cancellationToken)
    {
        return
        [
            await ImportConfiguredAsync(CatalogSources.Radar, cancellationToken),
            await ImportConfiguredAsync(CatalogSources.Vagalix, cancellationToken)
        ];
    }

    public async Task<ImportReport> ImportConfiguredAsync(string sourceCode, CancellationToken cancellationToken)
    {
        var started = _time.GetUtcNow();
        var source = SourceOptions(sourceCode);
        if (!Allowed(source))
        {
            return await FailAsync(sourceCode, started, "A fonte configurada não é um endereço HTTPS permitido.", cancellationToken);
        }

        try
        {
            var client = _http.CreateClient("catalog");
            using var response = await client.GetAsync(source.Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return await FailAsync(sourceCode, started, "A fonte pública não respondeu com o arquivo.", cancellationToken);
            }

            var length = response.Content.Headers.ContentLength;
            if (length is > MaximumBytes)
            {
                return await FailAsync(sourceCode, started, "O arquivo da fonte passou do tamanho aceito.", cancellationToken);
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.Length > MaximumBytes)
            {
                return await FailAsync(sourceCode, started, "O arquivo da fonte passou do tamanho aceito.", cancellationToken);
            }

            var content = System.Text.Encoding.UTF8.GetString(bytes);
            return await ImportContentAsync(sourceCode, content, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return await FailAsync(sourceCode, started, "Não foi possível baixar a fonte pública.", cancellationToken);
        }
    }

    public async Task<ImportReport> ImportContentAsync(string sourceCode, string content, CancellationToken cancellationToken)
    {
        var started = _time.GetUtcNow();
        IReadOnlyList<SourceSnapshot> snapshots;
        try
        {
            snapshots = sourceCode switch
            {
                CatalogSources.Radar => CatalogParsers.ParseRadar(content, started),
                CatalogSources.Vagalix => CatalogParsers.ParseVagalix(content, started),
                _ => throw new InvalidOperationException("Fonte desconhecida.")
            };
        }
        catch (Exception)
        {
            return await FailAsync(sourceCode, started, "O arquivo da fonte não pôde ser lido.", cancellationToken);
        }

        if (snapshots.Count == 0)
        {
            return await FailAsync(sourceCode, started, "O arquivo da fonte não trouxe registros.", cancellationToken);
        }

        var inserted = 0;
        var updated = 0;
        var unchanged = 0;
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var opportunities = await _db.Opportunities.Include(item => item.Sources).ToListAsync(cancellationToken);
        var bySource = opportunities
            .SelectMany(item => item.Sources.Select(source => (source.SourceCode, source.SourceKey, item)))
            .ToDictionary(item => (item.SourceCode, item.SourceKey), item => item.item);

        try
        {
        foreach (var snapshot in snapshots)
        {
            var sourceKey = CatalogText.Clip(snapshot.SourceKey, 500);
            if (bySource.TryGetValue((snapshot.SourceCode, sourceKey), out var current))
            {
                var before = current.SearchText;
                var knownSources = current.Sources.Select(item => item.Id).ToHashSet();
                current.AddSource(snapshot, started);
                MarkNewSources(current, knownSources);
                if (current.SearchText == before && SameFacts(current, snapshot))
                {
                    unchanged++;
                }
                else
                {
                    updated++;
                }

                continue;
            }

            var match = opportunities.Where(item =>
                item.MatchKey == snapshot.MatchKey
                && item.Sources.All(source => source.SourceCode != snapshot.SourceCode)
                && item.Sources.All(source => CatalogText.NoticesCompatible(source.NoticeNumber, snapshot.NoticeNumber))).ToArray();
            if (match.Length == 1)
            {
                var knownSources = match[0].Sources.Select(item => item.Id).ToHashSet();
                match[0].AddSource(snapshot, started);
                MarkNewSources(match[0], knownSources);
                bySource[(snapshot.SourceCode, sourceKey)] = match[0];
                updated++;
                continue;
            }

            var created = Opportunity.Create(snapshot, started);
            _db.Opportunities.Add(created);
            opportunities.Add(created);
            bySource[(snapshot.SourceCode, sourceKey)] = created;
            inserted++;
        }

        _db.OpportunityImports.Add(OpportunityImport.Finish(sourceCode, started, _time.GetUtcNow(), true, inserted, updated, unchanged, null));
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ImportReport(sourceCode, true, inserted, updated, unchanged, null);
        }
        catch (Exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            return await FailAsync(sourceCode, started, "A importação foi interrompida. Os registros anteriores foram mantidos.", cancellationToken);
        }
    }

    private void MarkNewSources(Opportunity opportunity, HashSet<Guid> knownSources)
    {
        foreach (var source in opportunity.Sources)
        {
            if (knownSources.Contains(source.Id))
            {
                continue;
            }

            _db.Entry(source).State = EntityState.Added;
        }
    }

    private CatalogSourceOptions SourceOptions(string sourceCode)
    {
        return sourceCode == CatalogSources.Vagalix ? _options.Vagalix : _options.Radar;
    }

    private static bool Allowed(CatalogSourceOptions source)
    {
        return Uri.TryCreate(source.Url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.Host.Equals(source.Host, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<ImportReport> FailAsync(string sourceCode, DateTimeOffset started, string error, CancellationToken cancellationToken)
    {
        _db.ChangeTracker.Clear();
        _db.OpportunityImports.Add(OpportunityImport.Finish(sourceCode, started, _time.GetUtcNow(), false, 0, 0, 0, error));
        await _db.SaveChangesAsync(cancellationToken);
        return new ImportReport(sourceCode, false, 0, 0, 0, error);
    }

    private static bool SameFacts(Opportunity opportunity, SourceSnapshot snapshot)
    {
        return opportunity.Institution == snapshot.Institution
            && opportunity.Board == snapshot.Board
            && opportunity.Vacancies == snapshot.Vacancies
            && opportunity.RegistrationEnd == snapshot.RegistrationEnd
            && opportunity.NoticeUrl == snapshot.NoticeUrl;
    }
}
