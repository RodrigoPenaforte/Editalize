namespace Editalize.Modules.Concursos.Domain;

public sealed class Opportunity
{
    private readonly List<OpportunitySource> _sources = [];

    private Opportunity()
    {
    }

    public Guid Id { get; private set; }

    public string MatchKey { get; private set; } = "";

    public string Institution { get; private set; } = "";

    public string? Acronym { get; private set; }

    public string? Sphere { get; private set; }

    public string? State { get; private set; }

    public string? City { get; private set; }

    public string? Region { get; private set; }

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

    public string SearchText { get; private set; } = "";

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyCollection<OpportunitySource> Sources => _sources;

    public static Opportunity Create(SourceSnapshot snapshot, DateTimeOffset now)
    {
        var opportunity = new Opportunity
        {
            Id = Guid.NewGuid(),
            CreatedAt = now
        };
        opportunity._sources.Add(OpportunitySource.Create(opportunity.Id, snapshot, now));
        opportunity.Project(now);
        return opportunity;
    }

    public void AddSource(SourceSnapshot snapshot, DateTimeOffset now)
    {
        var existing = _sources.SingleOrDefault(item => item.SourceCode == snapshot.SourceCode && item.SourceKey == snapshot.SourceKey);
        if (existing is null)
        {
            _sources.Add(OpportunitySource.Create(Id, snapshot, now));
        }
        else
        {
            existing.Replace(snapshot, now);
        }

        Project(now);
    }

    public string Situation(DateOnly today)
    {
        return CatalogSituation.Resolve(RegistrationStart, RegistrationEnd, StatusHint, today);
    }

    private void Project(DateTimeOffset now)
    {
        var ordered = _sources.OrderByDescending(item => item.Freshness).ToArray();
        Institution = First(ordered, item => item.Institution) ?? "";
        Acronym = First(ordered, item => item.Acronym);
        Sphere = First(ordered, item => item.Sphere);
        State = First(ordered, item => item.State);
        City = First(ordered, item => item.City);
        Region = BrazilianRegion.FromState(State);
        Board = First(ordered, item => item.Board);
        NoticeNumber = First(ordered, item => item.NoticeNumber);
        Year = FirstValue(ordered, item => item.Year);
        StatusHint = First(ordered, item => item.StatusHint);
        Vacancies = FirstValue(ordered, item => item.Vacancies);
        ReserveList = FirstValue(ordered, item => item.ReserveList);
        SalaryMin = FirstValue(ordered, item => item.SalaryMin);
        SalaryMax = FirstValue(ordered, item => item.SalaryMax);
        FeeMin = FirstValue(ordered, item => item.FeeMin);
        FeeMax = FirstValue(ordered, item => item.FeeMax);
        Education = First(ordered, item => item.Education);
        RegistrationStart = FirstValue(ordered, item => item.RegistrationStart);
        RegistrationEnd = FirstValue(ordered, item => item.RegistrationEnd);
        ExamDate = FirstValue(ordered, item => item.ExamDate);
        NoticeUrl = First(ordered, item => item.NoticeUrl);
        MatchKey = CatalogText.Clip(CatalogText.MatchKey(Institution, Year, State, Board, City), 600);
        SearchText = CatalogText.Clip(CatalogText.Fold(string.Join(' ', new[] { Institution, Acronym, Board, City, NoticeNumber, Sphere }.Where(item => !string.IsNullOrWhiteSpace(item)))), 900);
        UpdatedAt = now;
    }

    private static string? First(IEnumerable<OpportunitySource> sources, Func<OpportunitySource, string?> read)
    {
        return sources.Select(read).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
    }

    private static T? FirstValue<T>(IEnumerable<OpportunitySource> sources, Func<OpportunitySource, T?> read)
        where T : struct
    {
        foreach (var source in sources)
        {
            var value = read(source);
            if (value.HasValue)
            {
                return value;
            }
        }

        return null;
    }
}
