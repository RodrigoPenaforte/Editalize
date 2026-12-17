using System.Security.Claims;
using Editalize.Modules.Audit.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace Editalize.Api.Admin;

public sealed class AdminAccessResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _next = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (!authorizeResult.Succeeded && context.Request.Path.StartsWithSegments("/api/admin"))
        {
            try
            {
                var audit = context.RequestServices.GetService<IAuditRecorder>();
                if (audit is not null)
                {
                    Guid? actor = Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
                    await audit.RecordAsync(actor, "admin.access", "admin", "denied", context.RequestAborted);
                }
            }
            catch (Exception)
            {
                var logger = context.RequestServices.GetService<ILogger<AdminAccessResultHandler>>();
                logger?.LogWarning("A tentativa de acesso administrativo não pôde ser auditada.");
            }
        }

        await _next.HandleAsync(next, context, policy, authorizeResult);
    }
}
