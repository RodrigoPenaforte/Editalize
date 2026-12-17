namespace Editalize.Modules.Subscription.Domain;

public sealed class UserPlan
{
    public const string FreeCode = "free";
    public const string Active = "Active";

    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid PlanId { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public string Status { get; set; } = Active;
}
