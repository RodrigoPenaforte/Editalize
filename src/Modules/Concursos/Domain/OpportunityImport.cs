namespace Editalize.Modules.Concursos.Domain;

public sealed class OpportunityImport
{
    private OpportunityImport()
    {
    }

    public Guid Id { get; private set; }

    public string SourceCode { get; private set; } = "";

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset FinishedAt { get; private set; }

    public bool Succeeded { get; private set; }

    public int Inserted { get; private set; }

    public int Updated { get; private set; }

    public int Unchanged { get; private set; }

    public string? Error { get; private set; }

    public static OpportunityImport Finish(
        string sourceCode,
        DateTimeOffset startedAt,
        DateTimeOffset finishedAt,
        bool succeeded,
        int inserted,
        int updated,
        int unchanged,
        string? error)
    {
        return new OpportunityImport
        {
            Id = Guid.NewGuid(),
            SourceCode = sourceCode,
            StartedAt = startedAt,
            FinishedAt = finishedAt,
            Succeeded = succeeded,
            Inserted = inserted,
            Updated = updated,
            Unchanged = unchanged,
            Error = string.IsNullOrWhiteSpace(error) ? null : error.Trim()
        };
    }
}
