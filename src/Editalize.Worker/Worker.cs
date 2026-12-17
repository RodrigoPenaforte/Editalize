using Editalize.Modules.Concursos.Application;
using Editalize.Modules.Concursos.Infrastructure.Catalog;
using Editalize.Modules.Concursos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Editalize.Worker;

public sealed class Worker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly CatalogOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<Worker> _logger;

    public Worker(IServiceScopeFactory scopes, IOptions<CatalogOptions> options, TimeProvider time, ILogger<Worker> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _time = time;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Worker iniciado. A sincronização do catálogo roda às {Hour}h.", _options.SyncHourLocal);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_time.GetLocalNow().Hour == _options.SyncHourLocal)
                {
                    await SyncAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "A sincronização do catálogo falhou.");
            }

            await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
        }
    }

    private async Task SyncAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ConcursosDbContext>();
        var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        var finished = await db.OpportunityImports.AsNoTracking()
            .Where(item => item.Succeeded)
            .Select(item => new { item.SourceCode, item.FinishedAt })
            .ToListAsync(cancellationToken);
        var importer = scope.ServiceProvider.GetRequiredService<IOpportunityImport>();
        var pending = new[] { CatalogSources.Radar, CatalogSources.Vagalix }
            .Where(code => finished.All(item => item.SourceCode != code || DateOnly.FromDateTime(item.FinishedAt.ToLocalTime().DateTime) != today))
            .ToArray();
        if (pending.Length == 0)
        {
            return;
        }

        var reports = new List<ImportReport>();
        foreach (var code in pending)
        {
            reports.Add(await importer.ImportConfiguredAsync(code, cancellationToken));
        }
        foreach (var report in reports)
        {
            if (report.Succeeded)
            {
                _logger.LogInformation("Catálogo {Source}: {Inserted} novos, {Updated} atualizados.", report.SourceCode, report.Inserted, report.Updated);
            }
            else
            {
                _logger.LogWarning("Catálogo {Source} não foi atualizado: {Error}", report.SourceCode, report.Error);
            }
        }
    }
}
