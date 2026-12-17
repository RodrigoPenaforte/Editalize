using Editalize.Modules.Concursos.Application;

namespace Editalize.Modules.Concursos.Infrastructure.Persistence;

public sealed class NoContestMaterials : IContestMaterialGuard
{
    public Task<bool> HasAssociatedMaterialsAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken)
    {
        return Task.FromResult(false);
    }
}
