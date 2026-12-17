using Editalize.Modules.Concursos.Application;
using Editalize.Modules.Concursos.Domain;
using Microsoft.EntityFrameworkCore;

namespace Editalize.Modules.Concursos.Infrastructure.Persistence;

public sealed class ContestService : IContestService
{
    private readonly ConcursosDbContext _db;
    private readonly IContestQuota _quota;
    private readonly IContestMaterialGuard _materials;
    private readonly TimeProvider _time;

    public ContestService(ConcursosDbContext db, IContestQuota quota, IContestMaterialGuard materials, TimeProvider time)
    {
        _db = db;
        _quota = quota;
        _materials = materials;
        _time = time;
    }

    public async Task<ContestCommand> CreateAsync(Guid ownerId, ContestInput input, CancellationToken cancellationToken)
    {
        if (!TryDraft(input, out var draft, out var errors))
        {
            return Invalid(errors);
        }

        var contest = Contest.Create(ownerId, draft, _time.GetUtcNow());
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var allowance = await _quota.ReserveAsync(ownerId, contest.Id, cancellationToken);
        if (!allowance.Allowed)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Limited(allowance);
        }

        _db.Contests.Add(contest);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Success(contest, allowance);
    }

    public async Task<ContestCommand> AdoptAsync(Guid ownerId, Guid opportunityId, CancellationToken cancellationToken)
    {
        var opportunity = await _db.Opportunities.Include(item => item.Sources).FirstOrDefaultAsync(item => item.Id == opportunityId, cancellationToken);
        if (opportunity is null)
        {
            return Missing();
        }

        var existing = await _db.Contests.AsNoTracking().FirstOrDefaultAsync(item => item.OwnerId == ownerId && item.CatalogOpportunityId == opportunityId, cancellationToken);
        if (existing is not null)
        {
            return new ContestCommand(ContestCommandStatus.AlreadyLinked, Map(existing));
        }

        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        var currentYear = today.Year;
        var year = opportunity.Year is int informed && informed >= ContestRules.MinimumYear && informed <= currentYear + 5 ? opportunity.Year : null;
        var examDate = opportunity.ExamDate is DateOnly date && date.Year >= ContestRules.MinimumYear && date.Year <= currentYear + 10 ? opportunity.ExamDate : null;
        var situation = opportunity.Situation(today) switch
        {
            CatalogSituation.Open => ContestSituation.RegistrationOpen,
            CatalogSituation.Closed => ContestSituation.Closed,
            _ => ContestSituation.Preparing
        };
        var sources = string.Join(", ", opportunity.Sources.Select(item => item.SourceCode).Distinct());
        var notes = CatalogText.Clip($"Registro do catálogo público. Fontes: {sources}. Licença CC BY 4.0. O edital oficial prevalece sobre este resumo. {opportunity.NoticeUrl}", ContestRules.NotesMaxLength);
        if (!ContestRules.TryNormalize(
            CatalogText.Clip(opportunity.Institution, ContestRules.NameMaxLength),
            CatalogText.ClipOptional(opportunity.Institution, ContestRules.InstitutionMaxLength),
            CatalogText.ClipOptional(opportunity.Board, ContestRules.BoardMaxLength),
            null,
            CatalogText.ClipOptional(opportunity.State, ContestRules.RegionMaxLength),
            year,
            examDate,
            notes,
            situation.ToString(),
            currentYear,
            out var draft,
            out var errors))
        {
            return Invalid(errors);
        }

        var contest = Contest.Create(ownerId, draft, _time.GetUtcNow(), opportunity.Id);
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var allowance = await _quota.ReserveAsync(ownerId, contest.Id, cancellationToken);
        if (!allowance.Allowed)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Limited(allowance);
        }

        _db.Contests.Add(contest);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Success(contest, allowance);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            _db.ChangeTracker.Clear();
            var linked = await _db.Contests.AsNoTracking().FirstOrDefaultAsync(item => item.OwnerId == ownerId && item.CatalogOpportunityId == opportunityId, cancellationToken);
            return linked is null ? Missing() : new ContestCommand(ContestCommandStatus.AlreadyLinked, Map(linked));
        }
    }

    public async Task<ContestList> ListAsync(Guid ownerId, string? search, string? scope, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize switch
        {
            < 1 => 12,
            > 50 => 50,
            _ => pageSize
        };

        var query = _db.Contests.AsNoTracking().Where(item => item.OwnerId == ownerId);
        query = scope switch
        {
            "archived" => query.Where(item => item.ArchivedAt != null),
            "all" => query,
            _ => query.Where(item => item.ArchivedAt == null)
        };

        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            if (term.Length > 80)
            {
                term = term[..80];
            }

            query = query.Where(item =>
                item.Name.Contains(term)
                || (item.Institution != null && item.Institution.Contains(term))
                || (item.Role != null && item.Role.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(item => item.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(item => new ContestSummary(
                item.Id,
                item.Name,
                item.Institution,
                item.Board,
                item.Role,
                item.Region,
                item.Year,
                item.ExamDate,
                item.Situation.ToString(),
                item.ArchivedAt != null,
                item.UpdatedAt))
            .ToListAsync(cancellationToken);

        var allowance = await _quota.ReadAsync(ownerId, cancellationToken);
        return new ContestList(items, page, pageSize, total, allowance.LimitConfigured, allowance.Limit, allowance.Used);
    }

    public async Task<ContestDetails?> GetAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken)
    {
        var contest = await FindAsync(ownerId, contestId, tracking: false, cancellationToken);
        return contest is null ? null : Map(contest);
    }

    public async Task<ContestCommand> UpdateAsync(Guid ownerId, Guid contestId, ContestInput input, CancellationToken cancellationToken)
    {
        if (!TryDraft(input, out var draft, out var errors))
        {
            return Invalid(errors);
        }

        var contest = await FindAsync(ownerId, contestId, tracking: true, cancellationToken);
        if (contest is null)
        {
            return Missing();
        }

        contest.Update(draft, _time.GetUtcNow());
        await _db.SaveChangesAsync(cancellationToken);
        return Success(contest, null);
    }

    public Task<ContestCommand> ArchiveAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken)
    {
        return ChangeLifecycleAsync(ownerId, contestId, static (contest, now) => contest.Archive(now), cancellationToken);
    }

    public Task<ContestCommand> ReactivateAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken)
    {
        return ChangeLifecycleAsync(ownerId, contestId, static (contest, now) => contest.Reactivate(now), cancellationToken);
    }

    public async Task<ContestCommand> DeleteAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var contest = await FindAsync(ownerId, contestId, tracking: true, cancellationToken);
        if (contest is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Missing();
        }

        if (await _materials.HasAssociatedMaterialsAsync(ownerId, contestId, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ContestCommand(ContestCommandStatus.HasMaterials);
        }

        _db.Contests.Remove(contest);
        await _quota.ReleaseAsync(ownerId, contestId, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ContestCommand(ContestCommandStatus.Success);
    }

    private async Task<ContestCommand> ChangeLifecycleAsync(Guid ownerId, Guid contestId, Action<Contest, DateTimeOffset> change, CancellationToken cancellationToken)
    {
        var contest = await FindAsync(ownerId, contestId, tracking: true, cancellationToken);
        if (contest is null)
        {
            return Missing();
        }

        change(contest, _time.GetUtcNow());
        await _db.SaveChangesAsync(cancellationToken);
        return Success(contest, null);
    }

    private bool TryDraft(ContestInput input, out ContestDraft draft, out IReadOnlyDictionary<string, string[]> errors)
    {
        return ContestRules.TryNormalize(
            input.Name,
            input.Institution,
            input.Board,
            input.Role,
            input.Region,
            input.Year,
            input.ExamDate,
            input.Notes,
            input.Situation,
            _time.GetUtcNow().Year,
            out draft,
            out errors);
    }

    private Task<Contest?> FindAsync(Guid ownerId, Guid contestId, bool tracking, CancellationToken cancellationToken)
    {
        var query = tracking ? _db.Contests : _db.Contests.AsNoTracking();
        return query.SingleOrDefaultAsync(item => item.Id == contestId && item.OwnerId == ownerId, cancellationToken);
    }

    private static ContestCommand Success(Contest contest, ContestAllowance? allowance)
    {
        return new ContestCommand(
            ContestCommandStatus.Success,
            Map(contest),
            LimitConfigured: allowance?.LimitConfigured ?? false,
            ContestLimit: allowance?.Limit,
            ContestsUsed: allowance?.Used ?? 0);
    }

    private static ContestCommand Invalid(IReadOnlyDictionary<string, string[]> errors)
    {
        return new ContestCommand(ContestCommandStatus.ValidationFailed, Errors: errors);
    }

    private static ContestCommand Missing()
    {
        return new ContestCommand(ContestCommandStatus.NotFound);
    }

    private static ContestCommand Limited(ContestAllowance allowance)
    {
        return new ContestCommand(
            ContestCommandStatus.LimitReached,
            LimitConfigured: allowance.LimitConfigured,
            ContestLimit: allowance.Limit,
            ContestsUsed: allowance.Used);
    }

    private static ContestDetails Map(Contest contest)
    {
        return new ContestDetails(
            contest.Id,
            contest.Name,
            contest.Institution,
            contest.Board,
            contest.Role,
            contest.Region,
            contest.Year,
            contest.ExamDate,
            contest.Notes,
            contest.Situation.ToString(),
            contest.ArchivedAt is not null,
            contest.CreatedAt,
            contest.UpdatedAt);
    }
}
