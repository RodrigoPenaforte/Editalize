namespace Editalize.Modules.Subscription.Domain;

public sealed class UsageBalance
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Resource { get; set; } = "";

    public int Consumed { get; set; }
}
