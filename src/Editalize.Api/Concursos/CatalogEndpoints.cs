using System.Security.Claims;
using Editalize.Modules.Concursos.Application;
using Editalize.Modules.Concursos.Domain;
using Editalize.Modules.Concursos.Infrastructure.Catalog;
using Microsoft.AspNetCore.Antiforgery;

namespace Editalize.Api.Concursos;

public static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/catalogo").RequireAuthorization().RequireRateLimiting("catalog");

        group.MapGet("/oportunidades", async (
            ClaimsPrincipal principal,
            string? q,
            string? region,
            string? uf,
            string? board,
            int? year,
            string? situation,
            int? page,
            int? pageSize,
            IOpportunityCatalog catalog,
            CancellationToken cancellationToken) =>
        {
            var ownerId = ReadOwner(principal);
            if (ownerId is null)
            {
                return Results.Unauthorized();
            }

            var query = new OpportunityQuery(q, region, uf, board, year, NormalizeSituation(situation), page ?? 1, pageSize ?? 12);
            return Results.Ok(await catalog.SearchAsync(ownerId.Value, query, cancellationToken));
        });

        group.MapGet("/filtros", async (IOpportunityCatalog catalog, CancellationToken cancellationToken) =>
            Results.Ok(await catalog.FiltersAsync(cancellationToken)));

        group.MapPost("/oportunidades/{id:guid}/adicionar", async (
            Guid id,
            ClaimsPrincipal principal,
            IContestService contests,
            CancellationToken cancellationToken) =>
        {
            var ownerId = ReadOwner(principal);
            if (ownerId is null)
            {
                return Results.Unauthorized();
            }

            var outcome = await contests.AdoptAsync(ownerId.Value, id, cancellationToken);
            return outcome.Status switch
            {
                ContestCommandStatus.Success when outcome.Contest is not null => Results.Created($"/api/concursos/{outcome.Contest.Id}", new
                {
                    contest = outcome.Contest,
                    alreadyAdded = false,
                    limitConfigured = outcome.LimitConfigured,
                    contestLimit = outcome.ContestLimit,
                    contestsUsed = outcome.ContestsUsed
                }),
                ContestCommandStatus.AlreadyLinked when outcome.Contest is not null => Results.Ok(new
                {
                    contest = outcome.Contest,
                    alreadyAdded = true,
                    message = "Este concurso já está em Meus Concursos."
                }),
                ContestCommandStatus.NotFound => Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Oportunidade não encontrada."),
                ContestCommandStatus.LimitReached => Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "O plano atual não permite cadastrar outro concurso.",
                    extensions: new Dictionary<string, object?>
                    {
                        ["limitConfigured"] = outcome.LimitConfigured,
                        ["contestLimit"] = outcome.ContestLimit,
                        ["contestsUsed"] = outcome.ContestsUsed
                    }),
                _ => Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Não foi possível adicionar o concurso.")
            };
        }).AddEndpointFilter(RequireCsrf);
    }

    public static async Task<int> ImportAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var importer = scope.ServiceProvider.GetRequiredService<IOpportunityImport>();
        var reports = await importer.ImportConfiguredAsync(cancellationToken);
        foreach (var report in reports)
        {
            Console.WriteLine(report.Succeeded
                ? $"{report.SourceCode}: {report.Inserted} novos, {report.Updated} atualizados, {report.Unchanged} sem mudança."
                : $"{report.SourceCode}: falhou. {report.Error}");
        }

        return reports.All(item => item.Succeeded) ? 0 : 1;
    }

    private static string? NormalizeSituation(string? situation)
    {
        return situation switch
        {
            CatalogSituation.Open or CatalogSituation.Closed or CatalogSituation.Expected or "all" => situation == "all" ? null : situation,
            _ => null
        };
    }

    private static Guid? ReadOwner(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : null;
    }

    private static async ValueTask<object?> RequireCsrf(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            await context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context.HttpContext);
            return await next(context);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Falha na verificação de segurança.");
        }
    }
}
