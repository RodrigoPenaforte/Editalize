namespace Editalize.Modules.Subscription.Application;

public interface IFreePlanAssignment
{
    Task AssignAsync(Guid userId, CancellationToken cancellationToken);

    Task<string?> GetCodeAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetCodesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
}
