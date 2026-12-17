namespace Editalize.Modules.Audit.Application;

public interface IAuditRecorder
{
    Task RecordAsync(Guid? actorId, string action, string resource, string result, CancellationToken cancellationToken);
}
