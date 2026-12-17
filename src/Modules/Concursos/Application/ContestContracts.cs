using Editalize.Modules.Concursos.Domain;

namespace Editalize.Modules.Concursos.Application;

public sealed record ContestInput(
    string? Name,
    string? Institution,
    string? Board,
    string? Role,
    string? Region,
    int? Year,
    DateOnly? ExamDate,
    string? Notes,
    string? Situation);

public sealed record ContestSummary(
    Guid Id,
    string Name,
    string? Institution,
    string? Board,
    string? Role,
    string? Region,
    int? Year,
    DateOnly? ExamDate,
    string Situation,
    bool Archived,
    DateTimeOffset UpdatedAt);

public sealed record ContestDetails(
    Guid Id,
    string Name,
    string? Institution,
    string? Board,
    string? Role,
    string? Region,
    int? Year,
    DateOnly? ExamDate,
    string? Notes,
    string Situation,
    bool Archived,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record ContestList(
    IReadOnlyList<ContestSummary> Items,
    int Page,
    int PageSize,
    int Total,
    bool LimitConfigured,
    int? ContestLimit,
    int ContestsUsed);

public enum ContestCommandStatus
{
    Success,
    ValidationFailed,
    NotFound,
    LimitReached,
    HasMaterials,
    AlreadyLinked
}

public sealed record ContestCommand(
    ContestCommandStatus Status,
    ContestDetails? Contest = null,
    IReadOnlyDictionary<string, string[]>? Errors = null,
    bool LimitConfigured = false,
    int? ContestLimit = null,
    int ContestsUsed = 0);

public interface IContestService
{
    Task<ContestCommand> CreateAsync(Guid ownerId, ContestInput input, CancellationToken cancellationToken);

    Task<ContestList> ListAsync(Guid ownerId, string? search, string? scope, int page, int pageSize, CancellationToken cancellationToken);

    Task<ContestDetails?> GetAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken);

    Task<ContestCommand> UpdateAsync(Guid ownerId, Guid contestId, ContestInput input, CancellationToken cancellationToken);

    Task<ContestCommand> ArchiveAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken);

    Task<ContestCommand> ReactivateAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken);

    Task<ContestCommand> DeleteAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken);

    Task<ContestCommand> AdoptAsync(Guid ownerId, Guid opportunityId, CancellationToken cancellationToken);
}
