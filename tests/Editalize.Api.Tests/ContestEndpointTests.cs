using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Editalize.Modules.Concursos.Application;
using Editalize.Modules.Concursos.Infrastructure.Persistence;
using Editalize.Modules.Subscription.Domain;
using Editalize.Modules.Subscription.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Editalize.Api.Tests;

public sealed class TestContestMaterials : IContestMaterialGuard
{
    private readonly HashSet<Guid> _blocked = [];

    public void Block(Guid contestId)
    {
        _blocked.Add(contestId);
    }

    public void Clear()
    {
        _blocked.Clear();
    }

    public Task<bool> HasAssociatedMaterialsAsync(Guid ownerId, Guid contestId, CancellationToken cancellationToken)
    {
        return Task.FromResult(_blocked.Contains(contestId));
    }
}

[Collection("database")]
public class ContestEndpointTests
{
    private const string Password = "Senha-123";
    private readonly AuthApiFactory _factory;

    public ContestEndpointTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Anonymous_requests_are_rejected()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/concursos");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [RequiresSql]
    public async Task Invalid_name_is_rejected_before_saving()
    {
        using var client = await AuthorizedClientAsync();
        await LoginAsync(client, UniqueEmail());

        var response = await client.PostAsJsonAsync("/api/concursos", new { name = " ", situation = "Preparing" });
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("nome", body, StringComparison.OrdinalIgnoreCase);
    }

    [RequiresSql]
    public async Task Student_manages_only_their_own_contests()
    {
        var ownerEmail = UniqueEmail();
        var otherEmail = UniqueEmail();
        using var owner = await AuthorizedClientAsync();
        using var other = await AuthorizedClientAsync();
        var ownerUser = await LoginAsync(owner, ownerEmail);
        await LoginAsync(other, otherEmail);

        var foreignOwner = Guid.NewGuid();
        var created = await owner.PostAsJsonAsync("/api/concursos", new
        {
            name = "Polícia Federal",
            institution = "PF",
            role = "Agente",
            region = "Nacional",
            year = 2026,
            situation = "Preparing",
            ownerId = foreignOwner,
            notes = "'); DROP TABLE concursos.Contests;--"
        });
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        var contestId = createdBody.GetProperty("contest").GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<ConcursosDbContext>().Contests.SingleAsync(item => item.Id == contestId);
            Assert.Equal(ownerUser.GetProperty("id").GetGuid(), stored.OwnerId);
            Assert.NotEqual(foreignOwner, stored.OwnerId);
            Assert.Contains("DROP TABLE", stored.Notes);
        }

        var listed = await owner.GetFromJsonAsync<JsonElement>("/api/concursos");
        Assert.Equal(1, listed.GetProperty("total").GetInt32());
        Assert.False(listed.GetProperty("limitConfigured").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/concursos/{contestId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/concursos/{contestId}")).StatusCode);

        var edited = await other.PutAsJsonAsync($"/api/concursos/{contestId}", new { name = "Invadido", situation = "Closed" });
        Assert.Equal(HttpStatusCode.NotFound, edited.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/concursos/{contestId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/concursos/{contestId}/arquivar", null)).StatusCode);

        var archived = await owner.PostAsync($"/api/concursos/{contestId}/arquivar", null);
        Assert.Equal(HttpStatusCode.OK, archived.StatusCode);
        var active = await owner.GetFromJsonAsync<JsonElement>("/api/concursos?scope=active");
        var archivedList = await owner.GetFromJsonAsync<JsonElement>("/api/concursos?scope=archived");
        Assert.Equal(0, active.GetProperty("total").GetInt32());
        Assert.Equal(1, archivedList.GetProperty("total").GetInt32());

        var reactivated = await owner.PostAsync($"/api/concursos/{contestId}/reativar", null);
        Assert.Equal(HttpStatusCode.OK, reactivated.StatusCode);
        var updated = await owner.PutAsJsonAsync($"/api/concursos/{contestId}", new
        {
            name = "Polícia Federal",
            institution = "PF",
            board = "Cebraspe",
            role = "Escrivão",
            region = "DF",
            year = 2027,
            situation = "WaitingExam"
        });
        var updatedBody = await updated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("Cebraspe", updatedBody.GetProperty("board").GetString());
        Assert.Equal("WaitingExam", updatedBody.GetProperty("situation").GetString());

        for (var index = 0; index < 2; index++)
        {
            Assert.Equal(HttpStatusCode.Created, (await owner.PostAsJsonAsync("/api/concursos", new { name = $"Concurso {index + 2}", situation = "Preparing" })).StatusCode);
        }

        var page = await owner.GetFromJsonAsync<JsonElement>("/api/concursos?page=1&pageSize=2");
        Assert.Equal(3, page.GetProperty("total").GetInt32());
        Assert.Equal(2, page.GetProperty("items").GetArrayLength());
        var second = await owner.GetFromJsonAsync<JsonElement>("/api/concursos?page=2&pageSize=2");
        Assert.Equal(1, second.GetProperty("items").GetArrayLength());

        var removed = await owner.DeleteAsync($"/api/concursos/{contestId}");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/concursos/{contestId}")).StatusCode);
    }

    [RequiresSql]
    public async Task Plan_limit_is_enforced_for_parallel_creates()
    {
        using var scope = _factory.Services.CreateScope();
        var plans = scope.ServiceProvider.GetRequiredService<SubscriptionDbContext>();
        var plan = await plans.Plans.SingleAsync(item => item.Code == UserPlan.FreeCode);
        plan.ContestLimit = 1;
        await plans.SaveChangesAsync();

        try
        {
            using var first = await AuthorizedClientAsync();
            using var second = await AuthorizedClientAsync();
            var email = UniqueEmail();
            await LoginAsync(first, email);
            await LoginAsync(second, email);
            var payload = new { name = "Concurso limitado", situation = "Preparing" };

            var responses = await Task.WhenAll(
                first.PostAsJsonAsync("/api/concursos", payload),
                second.PostAsJsonAsync("/api/concursos", payload));

            Assert.Equal(1, responses.Count(item => item.StatusCode == HttpStatusCode.Created));
            Assert.Equal(1, responses.Count(item => item.StatusCode == HttpStatusCode.Conflict));

            var extra = await first.PostAsJsonAsync("/api/concursos", new { name = "Outro concurso", situation = "ExamDone" });
            Assert.Equal(HttpStatusCode.Conflict, extra.StatusCode);
        }
        finally
        {
            plans.ChangeTracker.Clear();
            var current = await plans.Plans.SingleAsync(item => item.Code == UserPlan.FreeCode);
            current.ContestLimit = null;
            await plans.SaveChangesAsync();
        }
    }

    [RequiresSql]
    public async Task Associated_materials_block_deletion()
    {
        using var client = await AuthorizedClientAsync();
        await LoginAsync(client, UniqueEmail());
        var created = await client.PostAsJsonAsync("/api/concursos", new { name = "Com materiais", situation = "Closed" });
        var contestId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("contest").GetProperty("id").GetGuid();
        var materials = _factory.Services.GetRequiredService<TestContestMaterials>();
        materials.Block(contestId);

        try
        {
            var deleted = await client.DeleteAsync($"/api/concursos/{contestId}");
            var body = await deleted.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.Conflict, deleted.StatusCode);
            Assert.Contains("materiais", body, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/concursos/{contestId}")).StatusCode);
        }
        finally
        {
            materials.Clear();
        }
    }

    private async Task<HttpClient> AuthorizedClientAsync()
    {
        var client = _factory.CreateBrowserClient();
        await client.GetAsync("/api/auth/antiforgery");
        return client;
    }

    private static async Task<JsonElement> LoginAsync(HttpClient client, string email)
    {
        var registered = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Estudante",
            email,
            password = Password,
            passwordConfirmation = Password
        });
        Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
        var logged = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, logged.StatusCode);
        return (await logged.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static string UniqueEmail()
    {
        return $"pessoa-{Guid.NewGuid():N}@editalize.test";
    }
}
