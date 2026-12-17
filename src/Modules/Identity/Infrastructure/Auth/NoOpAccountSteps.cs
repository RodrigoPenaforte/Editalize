using Editalize.Modules.Identity.Application;

namespace Editalize.Modules.Identity.Infrastructure.Auth;

internal sealed class NoOpNewAccountStep : INewAccountStep
{
    public Task OnCreatedAsync(Guid userId, CancellationToken cancellationToken) => Task.CompletedTask;
}

internal sealed class NoOpSecurityAudit : ISecurityAudit
{
    public Task RecordAsync(Guid? actorId, string action, string resource, string result, CancellationToken cancellationToken) => Task.CompletedTask;
}
