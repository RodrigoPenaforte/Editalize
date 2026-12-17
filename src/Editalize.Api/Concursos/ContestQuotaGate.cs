using System.Data;
using Editalize.Modules.Concursos.Application;
using Editalize.Modules.Concursos.Infrastructure.Persistence;
using Editalize.Modules.Subscription.Domain;
using Editalize.Modules.Subscription.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Editalize.Api.Concursos;

public sealed class ContestQuotaGate : IContestQuota
{
    private readonly ConcursosDbContext _contests;
    private readonly SubscriptionDbContext _subscription;
    private readonly TimeProvider _time;

    public ContestQuotaGate(ConcursosDbContext contests, SubscriptionDbContext subscription, TimeProvider time)
    {
        _contests = contests;
        _subscription = subscription;
        _time = time;
    }

    public async Task<ContestAllowance> ReadAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var used = await _contests.Contests.CountAsync(item => item.OwnerId == ownerId, cancellationToken);
        var limit = await LimitAsync(ownerId, cancellationToken);
        return new ContestAllowance(true, limit.Configured, limit.Value, used);
    }

    public async Task<ContestAllowance> ReserveAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken)
    {
        await JoinContestTransactionAsync(cancellationToken);
        await LockOwnerAsync(ownerId, cancellationToken);
        var used = await _contests.Contests.CountAsync(item => item.OwnerId == ownerId, cancellationToken);
        var limit = await LimitAsync(ownerId, cancellationToken);
        if (limit.Configured && limit.Value is int maximum && used >= maximum)
        {
            return new ContestAllowance(false, true, maximum, used);
        }

        await RecordAsync(ownerId, contestId, used + 1, 1, cancellationToken);
        return new ContestAllowance(true, limit.Configured, limit.Value, used + 1);
    }

    public async Task ReleaseAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken)
    {
        await JoinContestTransactionAsync(cancellationToken);
        await LockOwnerAsync(ownerId, cancellationToken);
        var used = await _contests.Contests.CountAsync(item => item.OwnerId == ownerId, cancellationToken);
        await RecordAsync(ownerId, contestId, Math.Max(0, used - 1), -1, cancellationToken);
    }

    private async Task RecordAsync(Guid ownerId, Guid contestId, int consumed, int quantity, CancellationToken cancellationToken)
    {
        var balance = await _subscription.UsageBalances
            .SingleOrDefaultAsync(item => item.UserId == ownerId && item.Resource == UsageResources.Contest, cancellationToken);
        if (balance is null)
        {
            balance = new UsageBalance
            {
                Id = Guid.NewGuid(),
                UserId = ownerId,
                Resource = UsageResources.Contest,
                Consumed = consumed
            };
            _subscription.UsageBalances.Add(balance);
        }
        else
        {
            balance.Consumed = consumed;
        }

        _subscription.UsageEntries.Add(new UsageEntry
        {
            Id = Guid.NewGuid(),
            UserId = ownerId,
            Resource = UsageResources.Contest,
            ReferenceId = contestId,
            Quantity = quantity,
            OccurredAt = _time.GetUtcNow()
        });
        await _subscription.SaveChangesAsync(cancellationToken);
    }

    private async Task<(bool Configured, int? Value)> LimitAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var plan = await _subscription.UserPlans
            .Where(item => item.UserId == ownerId && item.Status == UserPlan.Active)
            .Join(_subscription.Plans, item => item.PlanId, plan => plan.Id, (item, plan) => new { plan.ContestLimit })
            .FirstOrDefaultAsync(cancellationToken);

        return plan is null ? (false, null) : (plan.ContestLimit is not null, plan.ContestLimit);
    }

    private async Task JoinContestTransactionAsync(CancellationToken cancellationToken)
    {
        var current = _contests.Database.CurrentTransaction;
        if (current is null)
        {
            return;
        }

        var connection = _contests.Database.GetDbConnection();
        if (_subscription.Database.GetDbConnection() != connection)
        {
            _subscription.Database.SetDbConnection(connection);
        }

        if (_subscription.Database.CurrentTransaction?.GetDbTransaction() != current.GetDbTransaction())
        {
            await _subscription.Database.UseTransactionAsync(current.GetDbTransaction(), cancellationToken);
        }
    }

    private async Task LockOwnerAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var connection = _subscription.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.Transaction = _subscription.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = "sp_getapplock";
        command.CommandType = CommandType.StoredProcedure;
        command.Parameters.Add(new SqlParameter("@Resource", $"contest-quota:{ownerId}"));
        command.Parameters.Add(new SqlParameter("@LockMode", "Exclusive"));
        command.Parameters.Add(new SqlParameter("@LockOwner", "Transaction"));
        command.Parameters.Add(new SqlParameter("@LockTimeout", 10000));
        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.ReturnValue };
        command.Parameters.Add(result);
        await command.ExecuteNonQueryAsync(cancellationToken);
        if (result.Value is int code && code < 0)
        {
            throw new InvalidOperationException("Não foi possível reservar a vaga do concurso.");
        }
    }
}
