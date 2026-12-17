using System.Security.Claims;
using Editalize.Modules.Concursos.Application;
using Microsoft.AspNetCore.Antiforgery;

namespace Editalize.Api.Concursos;

public static class ContestEndpoints
{
    public static void MapContestEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/concursos").RequireAuthorization();

        group.MapGet("", async (ClaimsPrincipal principal, string? search, string? scope, int? page, int? pageSize, IContestService contests, CancellationToken cancellationToken) =>
        {
            var ownerId = ReadOwner(principal);
            if (ownerId is null)
            {
                return Results.Unauthorized();
            }

            var list = await contests.ListAsync(ownerId.Value, search, scope, page ?? 1, pageSize ?? 12, cancellationToken);
            return Results.Ok(list);
        });

        group.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal principal, IContestService contests, CancellationToken cancellationToken) =>
        {
            var ownerId = ReadOwner(principal);
            if (ownerId is null)
            {
                return Results.Unauthorized();
            }

            var contest = await contests.GetAsync(ownerId.Value, id, cancellationToken);
            return contest is null
                ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Concurso não encontrado.")
                : Results.Ok(contest);
        });

        group.MapPost("", async (ContestInput? input, ClaimsPrincipal principal, IContestService contests, CancellationToken cancellationToken) =>
        {
            var ownerId = ReadOwner(principal);
            if (ownerId is null)
            {
                return Results.Unauthorized();
            }

            if (input is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["Informe o nome do concurso."] });
            }

            return Write(await contests.CreateAsync(ownerId.Value, input, cancellationToken), created: true);
        }).AddEndpointFilter(RequireCsrf);

        group.MapPut("/{id:guid}", async (Guid id, ContestInput? input, ClaimsPrincipal principal, IContestService contests, CancellationToken cancellationToken) =>
        {
            var ownerId = ReadOwner(principal);
            if (ownerId is null)
            {
                return Results.Unauthorized();
            }

            if (input is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["Informe o nome do concurso."] });
            }

            return Write(await contests.UpdateAsync(ownerId.Value, id, input, cancellationToken), created: false);
        }).AddEndpointFilter(RequireCsrf);

        group.MapPost("/{id:guid}/arquivar", async (Guid id, ClaimsPrincipal principal, IContestService contests, CancellationToken cancellationToken) =>
        {
            var ownerId = ReadOwner(principal);
            return ownerId is null
                ? Results.Unauthorized()
                : Write(await contests.ArchiveAsync(ownerId.Value, id, cancellationToken), created: false);
        }).AddEndpointFilter(RequireCsrf);

        group.MapPost("/{id:guid}/reativar", async (Guid id, ClaimsPrincipal principal, IContestService contests, CancellationToken cancellationToken) =>
        {
            var ownerId = ReadOwner(principal);
            return ownerId is null
                ? Results.Unauthorized()
                : Write(await contests.ReactivateAsync(ownerId.Value, id, cancellationToken), created: false);
        }).AddEndpointFilter(RequireCsrf);

        group.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal principal, IContestService contests, CancellationToken cancellationToken) =>
        {
            var ownerId = ReadOwner(principal);
            if (ownerId is null)
            {
                return Results.Unauthorized();
            }

            var outcome = await contests.DeleteAsync(ownerId.Value, id, cancellationToken);
            return outcome.Status switch
            {
                ContestCommandStatus.Success => Results.NoContent(),
                ContestCommandStatus.NotFound => Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Concurso não encontrado."),
                ContestCommandStatus.HasMaterials => Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Este concurso tem materiais associados. Arquive-o ou remova esses materiais antes de excluir."),
                _ => Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Não foi possível excluir o concurso.")
            };
        }).AddEndpointFilter(RequireCsrf);
    }

    private static IResult Write(ContestCommand outcome, bool created)
    {
        return outcome.Status switch
        {
            ContestCommandStatus.Success when created && outcome.Contest is not null => Results.Created($"/api/concursos/{outcome.Contest.Id}", new
            {
                contest = outcome.Contest,
                limitConfigured = outcome.LimitConfigured,
                contestLimit = outcome.ContestLimit,
                contestsUsed = outcome.ContestsUsed
            }),
            ContestCommandStatus.Success when outcome.Contest is not null => Results.Ok(outcome.Contest),
            ContestCommandStatus.ValidationFailed => Results.ValidationProblem(new Dictionary<string, string[]>(outcome.Errors ?? new Dictionary<string, string[]>())),
            ContestCommandStatus.NotFound => Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Concurso não encontrado."),
            ContestCommandStatus.LimitReached => Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "O plano atual não permite cadastrar outro concurso.",
                extensions: new Dictionary<string, object?>
                {
                    ["limitConfigured"] = outcome.LimitConfigured,
                    ["contestLimit"] = outcome.ContestLimit,
                    ["contestsUsed"] = outcome.ContestsUsed
                }),
            _ => Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Não foi possível salvar o concurso.")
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
