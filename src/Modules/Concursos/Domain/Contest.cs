namespace Editalize.Modules.Concursos.Domain;

public sealed class Contest
{
    private Contest()
    {
    }

    public Guid Id { get; private set; }

    public Guid OwnerId { get; private set; }

    public string Name { get; private set; } = "";

    public string? Institution { get; private set; }

    public string? Board { get; private set; }

    public string? Role { get; private set; }

    public string? Region { get; private set; }

    public int? Year { get; private set; }

    public DateOnly? ExamDate { get; private set; }

    public string? Notes { get; private set; }

    public ContestSituation Situation { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid? CatalogOpportunityId { get; private set; }

    public static Contest Create(Guid ownerId, ContestDraft draft, DateTimeOffset now, Guid? catalogOpportunityId = null)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("O concurso precisa de um proprietário.", nameof(ownerId));
        }

        var contest = new Contest
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            CatalogOpportunityId = catalogOpportunityId,
            CreatedAt = now
        };
        contest.Apply(draft, now);
        return contest;
    }

    public void Update(ContestDraft draft, DateTimeOffset now)
    {
        Apply(draft, now);
    }

    public void Archive(DateTimeOffset now)
    {
        ArchivedAt ??= now;
        UpdatedAt = now;
    }

    public void Reactivate(DateTimeOffset now)
    {
        if (ArchivedAt is null)
        {
            return;
        }

        ArchivedAt = null;
        UpdatedAt = now;
    }

    private void Apply(ContestDraft draft, DateTimeOffset now)
    {
        Name = draft.Name;
        Institution = draft.Institution;
        Board = draft.Board;
        Role = draft.Role;
        Region = draft.Region;
        Year = draft.Year;
        ExamDate = draft.ExamDate;
        Notes = draft.Notes;
        Situation = draft.Situation;
        UpdatedAt = now;
    }
}
