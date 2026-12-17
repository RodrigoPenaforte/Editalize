namespace Editalize.Modules.Concursos.Application;

public sealed record OpportunitySourceInfo(
    string Code,
    string HomeUrl,
    string? RecordUrl,
    string License,
    DateTimeOffset CollectedAt,
    DateOnly? CheckedOn);

public sealed record OpportunityItem(
    Guid Id,
    string Institution,
    string? Acronym,
    string? Board,
    string? State,
    string? City,
    string? Region,
    string? Sphere,
    int? Year,
    string? NoticeNumber,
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
    string Situation,
    string SituationLabel,
    string? NoticeUrl,
    bool Added,
    IReadOnlyList<OpportunitySourceInfo> Sources);

public sealed record OpportunityPage(
    IReadOnlyList<OpportunityItem> Items,
    int Page,
    int PageSize,
    int Total,
    DateTimeOffset? UpdatedAt);

public sealed record OpportunityFilters(
    IReadOnlyList<string> Regions,
    IReadOnlyList<string> States,
    IReadOnlyList<string> Boards,
    IReadOnlyList<int> Years);

public sealed record OpportunityQuery(
    string? Text,
    string? Region,
    string? State,
    string? Board,
    int? Year,
    string? Situation,
    int Page,
    int PageSize);

public sealed record ImportReport(string SourceCode, bool Succeeded, int Inserted, int Updated, int Unchanged, string? Error);

public interface IOpportunityCatalog
{
    Task<OpportunityPage> SearchAsync(Guid ownerId, OpportunityQuery query, CancellationToken cancellationToken);

    Task<OpportunityFilters> FiltersAsync(CancellationToken cancellationToken);
}

public interface IOpportunityImport
{
    Task<ImportReport> ImportContentAsync(string sourceCode, string content, CancellationToken cancellationToken);

    Task<ImportReport> ImportConfiguredAsync(string sourceCode, CancellationToken cancellationToken);

    Task<IReadOnlyList<ImportReport>> ImportConfiguredAsync(CancellationToken cancellationToken);
}
