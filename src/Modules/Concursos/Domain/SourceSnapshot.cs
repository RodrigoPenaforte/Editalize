namespace Editalize.Modules.Concursos.Domain;

public sealed record SourceSnapshot(
    string SourceCode,
    string SourceKey,
    string Institution,
    string? Acronym,
    string? Sphere,
    string? State,
    string? City,
    string? Board,
    string? NoticeNumber,
    int? Year,
    string? StatusHint,
    int? Vacancies,
    bool? ReserveList,
    decimal? SalaryMin,
    decimal? SalaryMax,
    decimal? FeeMin,
    decimal? FeeMax,
    string? Education,
    DateOnly? RegistrationStart,
    DateOnly? RegistrationEnd,
    DateOnly? ExamDate,
    string? NoticeUrl,
    string? RecordUrl,
    string HomeUrl,
    string License,
    DateTimeOffset? CheckedAt,
    DateTimeOffset CollectedAt)
{
    public DateTimeOffset Freshness => CheckedAt ?? CollectedAt;

    public string MatchKey => CatalogText.Clip(CatalogText.MatchKey(Institution, Year, State, Board, City), 600);
}
