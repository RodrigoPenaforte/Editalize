namespace Editalize.Modules.Audit.Domain;

public sealed class AuditEntry
{
    public Guid Id { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public Guid? ActorId { get; set; }

    public string Action { get; set; } = "";

    public string Resource { get; set; } = "";

    public string Result { get; set; } = "";
}
