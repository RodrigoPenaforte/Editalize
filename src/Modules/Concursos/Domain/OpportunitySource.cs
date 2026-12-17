namespace Editalize.Modules.Concursos.Domain;

public sealed class OpportunitySource
{
    private OpportunitySource()
    {
    }

    public Guid Id { get; private set; }

    public Guid OpportunityId { get; private set; }

    public string SourceCode { get; private set; } = "";

    public string SourceKey { get; private set; } = "";

    public string Institution { get; private set; } = "";

    public string? Acronym { get; private set; }

    public string? Sphere { get; private set; }

    public string? State { get; private set; }

    public string? City { get; private set; }

    public string? Board { get; private set; }

    public string? NoticeNumber { get; private set; }

    public int? Year { get; private set; }

    public string? StatusHint { get; private set; }

    public int? Vacancies { get; private set; }

    public bool? ReserveList { get; private set; }

    public decimal? SalaryMin { get; private set; }

    public decimal? SalaryMax { get; private set; }

    public decimal? FeeMin { get; private set; }

    public decimal? FeeMax { get; private set; }

    public string? Education { get; private set; }

    public DateOnly? RegistrationStart { get; private set; }

    public DateOnly? RegistrationEnd { get; private set; }

    public DateOnly? ExamDate { get; private set; }

    public string? NoticeUrl { get; private set; }

    public string? RecordUrl { get; private set; }

    public string HomeUrl { get; private set; } = "";

    public string License { get; private set; } = "";

    public DateTimeOffset? CheckedAt { get; private set; }

    public DateTimeOffset CollectedAt { get; private set; }

    public DateTimeOffset LastSeenAt { get; private set; }

    public DateTimeOffset Freshness => CheckedAt ?? CollectedAt;

    public static OpportunitySource Create(Guid opportunityId, SourceSnapshot snapshot, DateTimeOffset now)
    {
        var source = new OpportunitySource
        {
            Id = Guid.NewGuid(),
            OpportunityId = opportunityId
        };
        source.Replace(snapshot, now);
        return source;
    }

    public void Replace(SourceSnapshot snapshot, DateTimeOffset now)
    {
        SourceCode = CatalogText.Clip(snapshot.SourceCode, 20);
        SourceKey = CatalogText.Clip(snapshot.SourceKey, 500);
        Institution = CatalogText.Clip(snapshot.Institution, 300);
        Acronym = Keep(Acronym, snapshot.Acronym, 40);
        Sphere = Keep(Sphere, snapshot.Sphere, 80);
        State = Keep(State, snapshot.State, 8);
        City = Keep(City, snapshot.City, 160);
        Board = Keep(Board, snapshot.Board, 200);
        NoticeNumber = Keep(NoticeNumber, snapshot.NoticeNumber, 80);
        Year = snapshot.Year ?? Year;
        StatusHint = Keep(StatusHint, snapshot.StatusHint, 20);
        Vacancies = snapshot.Vacancies ?? Vacancies;
        ReserveList = snapshot.ReserveList ?? ReserveList;
        SalaryMin = snapshot.SalaryMin ?? SalaryMin;
        SalaryMax = snapshot.SalaryMax ?? SalaryMax;
        FeeMin = snapshot.FeeMin ?? FeeMin;
        FeeMax = snapshot.FeeMax ?? FeeMax;
        Education = Keep(Education, snapshot.Education, 400);
        RegistrationStart = snapshot.RegistrationStart ?? RegistrationStart;
        RegistrationEnd = snapshot.RegistrationEnd ?? RegistrationEnd;
        ExamDate = snapshot.ExamDate ?? ExamDate;
        NoticeUrl = Keep(NoticeUrl, snapshot.NoticeUrl, 4000);
        RecordUrl = Keep(RecordUrl, snapshot.RecordUrl, 4000);
        HomeUrl = CatalogText.Clip(snapshot.HomeUrl, 300);
        License = CatalogText.Clip(snapshot.License, 40);
        CheckedAt = snapshot.CheckedAt ?? CheckedAt;
        CollectedAt = snapshot.CollectedAt;
        LastSeenAt = now;
    }

    private static string? Keep(string? current, string? incoming, int max)
    {
        var value = CatalogText.ClipOptional(incoming, max);
        return value ?? current;
    }

    public SourceSnapshot ToSnapshot()
    {
        return new SourceSnapshot(
            SourceCode,
            SourceKey,
            Institution,
            Acronym,
            Sphere,
            State,
            City,
            Board,
            NoticeNumber,
            Year,
            StatusHint,
            Vacancies,
            ReserveList,
            SalaryMin,
            SalaryMax,
            FeeMin,
            FeeMax,
            Education,
            RegistrationStart,
            RegistrationEnd,
            ExamDate,
            NoticeUrl,
            RecordUrl,
            HomeUrl,
            License,
            CheckedAt,
            CollectedAt);
    }
}
