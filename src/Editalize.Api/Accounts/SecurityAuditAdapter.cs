using Editalize.Modules.Audit.Application;
using Editalize.Modules.Identity.Application;

namespace Editalize.Api.Accounts;

public sealed class SecurityAuditAdapter : ISecurityAudit
{
    private readonly IAuditRecorder _audit;

    public SecurityAuditAdapter(IAuditRecorder audit)
    {
        _audit = audit;
    }

    public Task RecordAsync(Guid? actorId, string action, string resource, string result, CancellationToken cancellationToken)
    {
        return _audit.RecordAsync(actorId, action, resource, result, cancellationToken);
    }
}
