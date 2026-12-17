namespace Editalize.Modules.Concursos.Application;

public sealed record ContestAllowance(bool Allowed, bool LimitConfigured, int? Limit, int Used);

public interface IContestQuota
{
    Task<ContestAllowance> ReadAsync(Guid ownerId, CancellationToken cancellationToken);

    Task<ContestAllowance> ReserveAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken);

    Task ReleaseAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken);
}
