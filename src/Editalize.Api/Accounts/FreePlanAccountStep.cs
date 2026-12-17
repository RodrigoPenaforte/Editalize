using Editalize.Modules.Identity.Application;
using Editalize.Modules.Identity.Infrastructure.Persistence;
using Editalize.Modules.Subscription.Application;
using Editalize.Modules.Subscription.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Editalize.Api.Accounts;

public sealed class FreePlanAccountStep : INewAccountStep
{
    private readonly IdentityDbContext _identity;
    private readonly SubscriptionDbContext _subscription;
    private readonly IFreePlanAssignment _plans;

    public FreePlanAccountStep(IdentityDbContext identity, SubscriptionDbContext subscription, IFreePlanAssignment plans)
    {
        _identity = identity;
        _subscription = subscription;
        _plans = plans;
    }

    public async Task OnCreatedAsync(Guid userId, CancellationToken cancellationToken)
    {
        var current = _identity.Database.CurrentTransaction;
        if (current is not null)
        {
            var connection = _identity.Database.GetDbConnection();
            if (_subscription.Database.GetDbConnection() != connection)
            {
                _subscription.Database.SetDbConnection(connection);
            }

            await _subscription.Database.UseTransactionAsync(current.GetDbTransaction(), cancellationToken);
        }

        await _plans.AssignAsync(userId, cancellationToken);
    }
}
