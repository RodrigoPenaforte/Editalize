namespace Editalize.Modules.Concursos.Application;

public interface IContestMaterialGuard
{
    Task<bool> HasAssociatedMaterialsAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken);
}
