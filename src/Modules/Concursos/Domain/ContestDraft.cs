namespace Editalize.Modules.Concursos.Domain;

public readonly record struct ContestDraft(
    string Name,
    string? Institution,
    string? Board,
    string? Role,
    string? Region,
    int? Year,
    DateOnly? ExamDate,
    string? Notes,
    ContestSituation Situation);
