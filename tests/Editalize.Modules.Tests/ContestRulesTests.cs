using Editalize.Modules.Concursos.Domain;

namespace Editalize.Modules.Tests;

public class ContestRulesTests
{
    [Fact]
    public void Name_is_required_and_board_is_optional()
    {
        var missing = ContestRules.TryNormalize(null, null, null, null, null, null, null, null, "Preparing", 2026, out _, out var errors);

        Assert.False(missing);
        Assert.Contains("nome", errors["name"][0], StringComparison.OrdinalIgnoreCase);

        var created = ContestRules.TryNormalize("Polícia Federal", "PF", null, "Agente", "Nacional", 2026, null, null, "Preparing", 2026, out var draft, out var none);

        Assert.True(created);
        Assert.Empty(none);
        Assert.Null(draft.Board);
        Assert.Equal(ContestSituation.Preparing, draft.Situation);
    }

    [Fact]
    public void Unknown_situation_and_distant_year_are_rejected()
    {
        var situation = ContestRules.TryNormalize("Receita Federal", null, null, null, null, null, null, null, "Inventada", 2026, out _, out var situationErrors);
        var year = ContestRules.TryNormalize("Receita Federal", null, null, null, null, 1970, null, null, "Preparing", 2026, out _, out var yearErrors);

        Assert.False(situation);
        Assert.Contains("situação", situationErrors["situation"][0], StringComparison.OrdinalIgnoreCase);
        Assert.False(year);
        Assert.True(yearErrors.ContainsKey("year"));
    }

    [Fact]
    public void Archive_and_reactivate_keep_the_same_owner()
    {
        Assert.True(ContestRules.TryNormalize("Tribunal", null, null, null, null, null, null, null, "WaitingExam", 2026, out var draft, out _));
        var owner = Guid.NewGuid();
        var contest = Contest.Create(owner, draft, DateTimeOffset.Parse("2026-12-17T12:00:00Z"));
        contest.Archive(DateTimeOffset.Parse("2026-12-17T13:00:00Z"));
        contest.Reactivate(DateTimeOffset.Parse("2026-12-17T14:00:00Z"));

        Assert.Equal(owner, contest.OwnerId);
        Assert.Null(contest.ArchivedAt);
        Assert.Equal(ContestSituation.WaitingExam, contest.Situation);
    }
}
