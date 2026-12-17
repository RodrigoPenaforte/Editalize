using Editalize.Modules.Subscription.Application;
using Editalize.Modules.Subscription.Domain;
using Microsoft.EntityFrameworkCore;

namespace Editalize.Modules.Subscription.Infrastructure.Persistence;

public sealed class FreePlanAssignment : IFreePlanAssignment
{
    private readonly SubscriptionDbContext _db;
    private readonly TimeProvider _time;

    public FreePlanAssignment(SubscriptionDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task AssignAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await _db.UserPlans.AnyAsync(item => item.UserId == userId, cancellationToken))
        {
            return;
        }

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var plan = await _db.Plans.SingleOrDefaultAsync(item => item.Code == UserPlan.FreeCode, cancellationToken);
            if (plan is null)
            {
                plan = new Plan
                {
                    Id = Guid.NewGuid(),
                    Code = UserPlan.FreeCode,
                    Name = "Gratuito"
                };
                _db.Plans.Add(plan);
            }

            _db.UserPlans.Add(new UserPlan
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                PlanId = plan.Id,
                StartedAt = _time.GetUtcNow(),
                Status = UserPlan.Active
            });

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear();
                if (await _db.UserPlans.AnyAsync(item => item.UserId == userId, cancellationToken))
                {
                    return;
                }

                if (attempt == 1)
                {
                    throw;
                }
            }
        }
    }

    public async Task<string?> GetCodeAsync(Guid userId, CancellationToken cancellationToken)
    {
        var codes = await GetCodesAsync([userId], cancellationToken);
        return codes.GetValueOrDefault(userId);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetCodesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await _db.UserPlans
            .Where(item => userIds.Contains(item.UserId) && item.Status == UserPlan.Active)
            .Join(_db.Plans, item => item.PlanId, plan => plan.Id, (item, plan) => new { item.UserId, plan.Code })
            .ToDictionaryAsync(item => item.UserId, item => item.Code, cancellationToken);
    }
}
