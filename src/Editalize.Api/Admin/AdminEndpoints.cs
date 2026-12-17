using System.Security.Claims;
using Editalize.Modules.Identity.Infrastructure.Sessions;
using Microsoft.AspNetCore.Antiforgery;

namespace Editalize.Api.Admin;

public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin").RequireAuthorization("Owner");

        group.MapGet("/summary", async (AdminUserService admin, CancellationToken cancellationToken) =>
        {
            var summary = await admin.SummaryAsync(cancellationToken);
            return Results.Ok(new { users = summary.Users, suspended = summary.Suspended, usageRecorded = false });
        });

        group.MapGet("/users", async (string? search, int? page, int? pageSize, string? sort, string? direction, AdminUserService admin, CancellationToken cancellationToken) =>
        {
            var result = await admin.ListAsync(search, page ?? 1, pageSize ?? 20, sort, direction, cancellationToken);
            return Results.Ok(new { items = result.Items, total = result.Total, page = Math.Max(1, page ?? 1), pageSize = Math.Clamp(pageSize ?? 20, 1, 50) });
        });

        group.MapGet("/users/{id:guid}", async (Guid id, AdminUserService admin, CancellationToken cancellationToken) =>
        {
            var user = await admin.GetAsync(id, cancellationToken);
            return user is null ? Results.NotFound() : Results.Ok(user);
        });

        group.MapPost("/users/{id:guid}/suspend", async (Guid id, ClaimsPrincipal principal, AdminUserService admin, CancellationToken cancellationToken) =>
            await ChangeAsync(principal, id, true, admin, cancellationToken))
            .AddEndpointFilter(RequireCsrf);

        group.MapPost("/users/{id:guid}/reactivate", async (Guid id, ClaimsPrincipal principal, AdminUserService admin, CancellationToken cancellationToken) =>
            await ChangeAsync(principal, id, false, admin, cancellationToken))
            .AddEndpointFilter(RequireCsrf);
    }

    private static async Task<IResult> ChangeAsync(ClaimsPrincipal principal, Guid id, bool suspended, AdminUserService admin, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor))
        {
            return Results.Unauthorized();
        }

        var result = await admin.SetSuspendedAsync(actor, id, suspended, cancellationToken);
        return result switch
        {
            "missing" => Results.NotFound(),
            "last-owner" => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "O último proprietário ativo não pode ser suspenso."),
            _ => Results.NoContent()
        };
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
