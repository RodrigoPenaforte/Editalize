namespace Editalize.Modules.Subscription.Domain;

public sealed class UsageEntry
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Resource { get; set; } = "";

    public Guid ReferenceId { get; set; }

    public int Quantity { get; set; }

    public DateTimeOffset OccurredAt { get; set; }
}
