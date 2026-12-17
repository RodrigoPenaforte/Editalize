using Editalize.Modules.Identity.Application;
using Editalize.Modules.Identity.Domain;
using Editalize.Modules.Identity.Infrastructure.Persistence;
using Editalize.Modules.Identity.Infrastructure.Sessions;
using Editalize.Modules.Subscription.Application;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Editalize.Api.Admin;

public sealed record AdminUserItem(
    Guid Id,
    string Name,
    string Email,
    bool EmailConfirmed,
    DateTimeOffset CreatedAt,
    string AccountStatus,
    IReadOnlyList<string> Roles,
    string? PlanCode);

public sealed record AdminUserDetail(
    Guid Id,
    string Name,
    string Email,
    bool EmailConfirmed,
    DateTimeOffset CreatedAt,
    string AccountStatus,
    IReadOnlyList<string> Roles,
    string? PlanCode,
    bool UsageRecorded);

public sealed class AdminUserService
{
    private readonly IdentityDbContext _db;
    private readonly UserManager<EditalizeUser> _users;
    private readonly IUserSessionStore _sessions;
    private readonly IFreePlanAssignment _plans;
    private readonly ISecurityAudit _audit;
    private readonly TimeProvider _time;

    public AdminUserService(
        IdentityDbContext db,
        UserManager<EditalizeUser> users,
        IUserSessionStore sessions,
        IFreePlanAssignment plans,
        ISecurityAudit audit,
        TimeProvider time)
    {
        _db = db;
        _users = users;
        _sessions = sessions;
        _plans = plans;
        _audit = audit;
        _time = time;
    }

    public async Task<(int Users, int Suspended)> SummaryAsync(CancellationToken cancellationToken)
    {
        var users = await _db.Users.CountAsync(cancellationToken);
        var suspended = await _db.Users.CountAsync(user => user.SuspendedAt != null, cancellationToken);
        return (users, suspended);
    }

    public async Task<(IReadOnlyList<AdminUserItem> Items, int Total)> ListAsync(
        string? search,
        int page,
        int pageSize,
        string? sort,
        string? direction,
        CancellationToken cancellationToken)
    {
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (term is { Length: > 100 })
        {
            term = term[..100];
        }

        var query = _db.Users.AsNoTracking();
        if (term is not null)
        {
            query = query.Where(user => user.DisplayName.Contains(term) || (user.Email != null && user.Email.Contains(term)));
        }

        var descending = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase);
        query = sort switch
        {
            "email" when descending => query.OrderByDescending(user => user.Email),
            "email" => query.OrderBy(user => user.Email),
            "createdAt" when descending => query.OrderByDescending(user => user.CreatedAt),
            "createdAt" => query.OrderBy(user => user.CreatedAt),
            _ when descending => query.OrderByDescending(user => user.DisplayName),
            _ => query.OrderBy(user => user.DisplayName)
        };

        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, 50);
        var total = await query.CountAsync(cancellationToken);
        var users = await query.Skip((safePage - 1) * safeSize).Take(safeSize).ToListAsync(cancellationToken);
        var items = await ComposeAsync(users, cancellationToken);
        return (items, total);
    }

    public async Task<AdminUserDetail?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _db.Users.AsNoTracking().SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var item = (await ComposeAsync([user], cancellationToken))[0];
        return new AdminUserDetail(
            item.Id,
            item.Name,
            item.Email,
            item.EmailConfirmed,
            item.CreatedAt,
            item.AccountStatus,
            item.Roles,
            item.PlanCode,
            UsageRecorded: false);
    }

    public async Task<string> SetSuspendedAsync(Guid actorId, Guid userId, bool suspended, CancellationToken cancellationToken)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return "missing";
        }

        if (suspended && user.SuspendedAt is null)
        {
            var owners = await _users.GetUsersInRoleAsync(Roles.Owner);
            var activeOwners = owners.Count(item => item.SuspendedAt is null);
            var targetIsOwner = await _users.IsInRoleAsync(user, Roles.Owner);
            if (!AccountGuard.CanSuspend(targetIsOwner, activeOwners))
            {
                await _audit.RecordAsync(actorId, "user.suspend", "user", "refused", cancellationToken);
                return "last-owner";
            }

            user.SuspendedAt = _time.GetUtcNow();
            await _users.UpdateAsync(user);
            await _users.UpdateSecurityStampAsync(user);
            await _sessions.RevokeAllAsync(user.Id, cancellationToken);
            await _audit.RecordAsync(actorId, "user.suspend", "user", "success", cancellationToken);
            return "ok";
        }

        if (!suspended && user.SuspendedAt is not null)
        {
            user.SuspendedAt = null;
            await _users.UpdateAsync(user);
            await _audit.RecordAsync(actorId, "user.reactivate", "user", "success", cancellationToken);
        }

        return "ok";
    }

    private async Task<IReadOnlyList<AdminUserItem>> ComposeAsync(IReadOnlyList<EditalizeUser> users, CancellationToken cancellationToken)
    {
        if (users.Count == 0)
        {
            return [];
        }

        var ids = users.Select(user => user.Id).ToArray();
        var roles = await (
            from link in _db.UserRoles
            join role in _db.Roles on link.RoleId equals role.Id
            where ids.Contains(link.UserId)
            select new { link.UserId, role.Name }).ToListAsync(cancellationToken);
        var plans = await _plans.GetCodesAsync(ids, cancellationToken);

        return users.Select(user => new AdminUserItem(
            user.Id,
            user.DisplayName,
            user.Email ?? "",
            user.EmailConfirmed,
            user.CreatedAt,
            user.SuspendedAt is null ? AccountStates.Active : AccountStates.Suspended,
            roles.Where(role => role.UserId == user.Id).Select(role => role.Name ?? "").Where(name => name.Length > 0).ToArray(),
            plans.GetValueOrDefault(user.Id))).ToArray();
    }
}
