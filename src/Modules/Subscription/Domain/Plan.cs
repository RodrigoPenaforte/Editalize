namespace Editalize.Modules.Subscription.Domain;

public sealed class Plan
{
    public Guid Id { get; set; }

    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public int? FlashcardGenerationLimit { get; set; }

    public int? EditalProcessingLimit { get; set; }

    public int? ExamProcessingLimit { get; set; }

    public int? AiUsageLimit { get; set; }

    public int? ContestLimit { get; set; }
}
