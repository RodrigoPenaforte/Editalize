using Editalize.Modules.Audit.Application;
using Editalize.Modules.Audit.Domain;

namespace Editalize.Modules.Audit.Infrastructure.Persistence;

public sealed class AuditRecorder : IAuditRecorder
{
    private readonly AuditDbContext _db;
    private readonly TimeProvider _time;

    public AuditRecorder(AuditDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task RecordAsync(Guid? actorId, string action, string resource, string result, CancellationToken cancellationToken)
    {
        _db.Entries.Add(new AuditEntry
        {
            Id = Guid.NewGuid(),
            OccurredAt = _time.GetUtcNow(),
            ActorId = actorId,
            Action = Trim(action, 80),
            Resource = Trim(resource, 80),
            Result = Trim(result, 40)
        });
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static string Trim(string value, int max)
    {
        var text = value.Trim();
        return text.Length <= max ? text : text[..max];
    }
}
