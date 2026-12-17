using Editalize.Modules.Concursos.Application;
using Editalize.Modules.Concursos.Domain;
using Editalize.Modules.Concursos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Editalize.Modules.Concursos.Infrastructure.Catalog;

public sealed class OpportunitySearchService : IOpportunityCatalog
{
    private readonly ConcursosDbContext _db;
    private readonly TimeProvider _time;

    public OpportunitySearchService(ConcursosDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<OpportunityPage> SearchAsync(Guid ownerId, OpportunityQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Clamp(query.Page, 1, 400);
        var pageSize = Math.Clamp(query.PageSize, 1, 24);
        var text = CatalogText.Fold(query.Text);
        if (text.Length > 80)
        {
            text = text[..80];
        }

        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        var rows = Filtered(text, query);
        var total = await rows.CountAsync(cancellationToken);
        var pageRows = await rows
            .OrderByDescending(item => item.RegistrationEnd)
            .ThenBy(item => item.Institution)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(item => item.Sources)
            .ToListAsync(cancellationToken);
        var linked = await _db.Contests.AsNoTracking()
            .Where(item => item.OwnerId == ownerId && item.CatalogOpportunityId != null)
            .Select(item => item.CatalogOpportunityId!.Value)
            .ToListAsync(cancellationToken);
        var linkedIds = linked.ToHashSet();
        var updated = await _db.OpportunityImports.AsNoTracking()
            .Where(item => item.Succeeded)
            .OrderByDescending(item => item.FinishedAt)
            .Select(item => (DateTimeOffset?)item.FinishedAt)
            .FirstOrDefaultAsync(cancellationToken);
        return new OpportunityPage(pageRows.Select(item => Map(item, today, linkedIds.Contains(item.Id))).ToArray(), page, pageSize, total, updated);
    }

    public async Task<OpportunityFilters> FiltersAsync(CancellationToken cancellationToken)
    {
        var states = await _db.Opportunities.AsNoTracking().Where(item => item.State != null).Select(item => item.State!).Distinct().OrderBy(item => item).ToListAsync(cancellationToken);
        var boards = await _db.Opportunities.AsNoTracking().Where(item => item.Board != null).Select(item => item.Board!).Distinct().OrderBy(item => item).ToListAsync(cancellationToken);
        var years = await _db.Opportunities.AsNoTracking().Where(item => item.Year != null).Select(item => item.Year!.Value).Distinct().OrderByDescending(item => item).ToListAsync(cancellationToken);
        return new OpportunityFilters([BrazilianRegion.North, BrazilianRegion.Northeast, BrazilianRegion.CentralWest, BrazilianRegion.Southeast, BrazilianRegion.South], states, boards, years);
    }

    private IQueryable<Opportunity> Filtered(string text, OpportunityQuery query)
    {
        var rows = _db.Opportunities.AsNoTracking().AsQueryable();
        if (text.Length > 0)
        {
            rows = rows.Where(item => item.SearchText.Contains(text));
        }

        if (BrazilianRegion.Known(query.Region))
        {
            var region = query.Region!;
            rows = rows.Where(item => item.Region == region);
        }

        var state = CatalogText.Clean(query.State)?.ToUpperInvariant();
        if (state is not null && state.Length == 2)
        {
            rows = rows.Where(item => item.State == state);
        }

        var board = CatalogText.Clean(query.Board);
        if (board is not null)
        {
            rows = rows.Where(item => item.Board == board);
        }

        if (query.Year is >= 1980 and <= 2100)
        {
            var year = query.Year.Value;
            rows = rows.Where(item => item.Year == year);
        }

        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        return query.Situation switch
        {
            CatalogSituation.Open => rows.Where(item =>
                (item.RegistrationEnd != null && item.RegistrationEnd >= today && (item.RegistrationStart == null || item.RegistrationStart <= today))
                || (item.RegistrationEnd == null && (item.RegistrationStart == null || item.RegistrationStart <= today) && item.StatusHint == CatalogSituation.Open)),
            CatalogSituation.Closed => rows.Where(item =>
                (item.RegistrationEnd != null && item.RegistrationEnd < today)
                || (item.RegistrationEnd == null && (item.RegistrationStart == null || item.RegistrationStart <= today) && item.StatusHint == CatalogSituation.Closed)),
            CatalogSituation.Expected => rows.Where(item =>
                item.RegistrationStart != null && item.RegistrationStart > today && (item.RegistrationEnd == null || item.RegistrationEnd >= today)
                || (item.RegistrationStart == null && item.RegistrationEnd == null && item.StatusHint == CatalogSituation.Expected)),
            _ => rows
        };
    }

    private static OpportunityItem Map(Opportunity item, DateOnly today, bool added)
    {
        var situation = item.Situation(today);
        return new OpportunityItem(
            item.Id,
            item.Institution,
            item.Acronym,
            item.Board,
            item.State,
            item.City,
            item.Region,
            item.Sphere,
            item.Year,
            item.NoticeNumber,
            item.Vacancies,
            item.ReserveList,
            item.SalaryMin,
            item.SalaryMax,
            item.FeeMin,
            item.FeeMax,
            item.Education,
            item.RegistrationStart,
            item.RegistrationEnd,
            item.ExamDate,
            situation,
            CatalogSituation.Label(situation),
            item.NoticeUrl,
            added,
            item.Sources.Select(source => new OpportunitySourceInfo(source.SourceCode, source.HomeUrl, source.RecordUrl, source.License, source.CollectedAt, source.CheckedAt is null ? null : DateOnly.FromDateTime(source.CheckedAt.Value.UtcDateTime))).ToArray());
    }
}
