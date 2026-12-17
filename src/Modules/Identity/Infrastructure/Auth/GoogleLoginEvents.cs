using System.Security.Claims;
using Editalize.Modules.Identity.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Editalize.Modules.Identity.Infrastructure.Auth;

public sealed class GoogleLoginEvents : OAuthEvents
{
    public override async Task TicketReceived(TicketReceivedContext context)
    {
        var auth = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
        var options = context.HttpContext.RequestServices.GetRequiredService<IOptions<AuthOptions>>().Value;
        var principal = context.Principal;
        var email = principal?.FindFirstValue(ClaimTypes.Email);
        var verified = string.Equals(principal?.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase);
        var name = principal?.FindFirstValue(ClaimTypes.Name);
        var key = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid? currentUserId = null;
        var properties = context.Properties ?? new AuthenticationProperties();
        if (properties.Items.TryGetValue("linkUserId", out var raw) && Guid.TryParse(raw, out var parsed))
        {
            currentUserId = parsed;
        }

        var returnUrl = properties.Items.TryGetValue("returnUrl", out var requested)
            ? requested
            : "/app";

        if (string.IsNullOrWhiteSpace(key))
        {
            Finish(context, options, "/entrar?erro=falha");
            return;
        }

        var result = await auth.CompleteExternalLoginAsync(
            new ExternalLoginData("Google", key, email, verified, name),
            currentUserId,
            ClientContextFactory.From(context.HttpContext),
            context.HttpContext.RequestAborted);

        var destination = result.Decision switch
        {
            ExternalAccountDecision.CreateStudent => SafePath(returnUrl),
            ExternalAccountDecision.SignInKnownLogin => result.MfaRequired ? "/entrar/verificacao" : SafePath(returnUrl),
            ExternalAccountDecision.LinkToCurrentUser => "/app?vinculo=ok",
            ExternalAccountDecision.RejectEmailMatch => "/entrar?erro=conta-existente",
            _ => "/entrar?erro=falha"
        };

        Finish(context, options, destination);
    }

    public override Task RemoteFailure(RemoteFailureContext context)
    {
        var options = context.HttpContext.RequestServices.GetRequiredService<IOptions<AuthOptions>>().Value;
        var cancelled = string.Equals(context.Request.Query["error"], "access_denied", StringComparison.Ordinal);
        Finish(context, options, cancelled ? "/entrar?erro=cancelado" : "/entrar?erro=falha");
        return Task.CompletedTask;
    }

    private static void Finish(HandleRequestContext<RemoteAuthenticationOptions> context, AuthOptions options, string path)
    {
        context.Response.Redirect(FrontendUrl.Combine(options.FrontendBaseUrl, path));
        context.HandleResponse();
    }

    private static string SafePath(string? value)
    {
        return ReturnUrl.Normalize(value);
    }
}

public static class ReturnUrl
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "/app";
        }

        var candidate = value.Trim();
        if (!candidate.StartsWith('/') || candidate.StartsWith("//") || candidate.StartsWith("/\\") || candidate.Contains('\\') || candidate.Contains("://", StringComparison.Ordinal))
        {
            return "/app";
        }

        return candidate;
    }
}

public static class FrontendUrl
{
    public static string Combine(string baseUrl, string pathAndQuery)
    {
        var path = pathAndQuery.StartsWith('/') ? pathAndQuery : "/" + pathAndQuery;
        return $"{baseUrl.TrimEnd('/')}{path}";
    }
}

public static class ClientContextFactory
{
    public static ClientContext From(HttpContext http)
    {
        return new ClientContext(
            http.Connection.RemoteIpAddress?.ToString(),
            http.Request.Headers.UserAgent.ToString());
    }
}
