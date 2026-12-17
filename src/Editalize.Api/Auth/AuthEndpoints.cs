using System.Security.Claims;
using Editalize.Modules.Identity.Application;
using Editalize.Modules.Subscription.Application;
using Editalize.Modules.Identity.Infrastructure.Auth;
using Editalize.Modules.Identity.Infrastructure.Persistence;
using Editalize.Modules.Identity.Infrastructure.Sessions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Editalize.Api.Auth;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth");

        group.MapGet("/antiforgery", (HttpContext http, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(http);
            var secure = http.RequestServices.GetRequiredService<IHostEnvironment>().IsProduction();
            http.Response.Cookies.Append(
                secure ? "__Host-Editalize.Csrf" : "Editalize.Csrf",
                tokens.RequestToken ?? "",
                new CookieOptions
                {
                    HttpOnly = false,
                    Secure = http.Request.IsHttps || secure,
                    SameSite = SameSiteMode.Lax,
                    Path = "/"
                });
            return Results.NoContent();
        });

        group.MapPost("/register", async (RegisterRequest? request, IAuthService auth, CancellationToken cancellationToken) =>
            await WriteAsync(request, () => auth.RegisterAsync(request!, cancellationToken), StatusCodes.Status400BadRequest))
            .AddEndpointFilter(RequireCsrf)
            .RequireRateLimiting("register");

        group.MapPost("/login", async (LoginRequest? request, IAuthService auth, HttpContext http, CancellationToken cancellationToken) =>
        {
            if (request is null)
            {
                return MissingBody();
            }

            var outcome = await auth.LoginAsync(request, ClientContextFactory.From(http), cancellationToken);
            if (outcome.Status is AuthStatus.Success or AuthStatus.TwoFactorRequired)
            {
                IssueCsrf(http);
            }

            return MapOutcome(outcome, StatusCodes.Status401Unauthorized);
        })
            .AddEndpointFilter(RequireCsrf)
            .RequireRateLimiting("login");

        group.MapPost("/logout", async (ClaimsPrincipal principal, IAuthService auth, HttpContext http, CancellationToken cancellationToken) =>
        {
            await auth.LogoutAsync(principal.FindFirstValue(UserSessionStore.TokenClaim), cancellationToken);
            http.User = new ClaimsPrincipal(new ClaimsIdentity());
            IssueCsrf(http);
            return Results.NoContent();
        }).AddEndpointFilter(RequireCsrf);

        group.MapGet("/me", async (ClaimsPrincipal principal, IAuthService auth, IFreePlanAssignment plans, CancellationToken cancellationToken) =>
        {
            var userId = ReadUserId(principal);
            if (userId is null)
            {
                return Results.Unauthorized();
            }

            var plan = await plans.GetCodeAsync(userId.Value, cancellationToken);
            var user = await auth.GetCurrentUserAsync(userId.Value, principal.HasClaim(AuthClaims.Amr, AuthClaims.Mfa), plan, cancellationToken);
            return user is null ? Results.Unauthorized() : Results.Ok(user);
        });

        group.MapPost("/mfa/login", async (MfaCodeRequest? request, bool? recovery, IMfaService mfa, HttpContext http, CancellationToken cancellationToken) =>
        {
            if (request is null)
            {
                return MissingBody();
            }

            var outcome = await mfa.CompleteLoginAsync(request.Code, recovery == true, ClientContextFactory.From(http), cancellationToken);
            if (outcome.Status == AuthStatus.Success)
            {
                IssueCsrf(http);
            }

            return MapOutcome(outcome, StatusCodes.Status401Unauthorized);
        })
            .AddEndpointFilter(RequireCsrf)
            .RequireRateLimiting("login");

        group.MapGet("/mfa/setup", async (ClaimsPrincipal principal, IMfaService mfa, CancellationToken cancellationToken) =>
        {
            var userId = ReadUserId(principal);
            if (userId is null)
            {
                return Results.Unauthorized();
            }

            var setup = await mfa.StartSetupAsync(userId.Value, cancellationToken);
            return setup is null ? Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "A configuração do MFA não está disponível.") : Results.Ok(setup);
        }).RequireAuthorization("OwnerSetup");

        group.MapPost("/mfa/setup", async (MfaCodeRequest? request, ClaimsPrincipal principal, IMfaService mfa, IFreePlanAssignment plans, HttpContext http, CancellationToken cancellationToken) =>
        {
            if (request is null || string.IsNullOrWhiteSpace(request.Code))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["code"] = ["Informe o código."] });
            }

            var userId = ReadUserId(principal);
            if (userId is null)
            {
                return Results.Unauthorized();
            }

            var activation = await mfa.ConfirmSetupAsync(userId.Value, request.Code, principal.FindFirstValue(UserSessionStore.TokenClaim), ClientContextFactory.From(http), cancellationToken);
            if (activation is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: AuthService.InvalidTokenMessage);
            }

            var plan = await plans.GetCodeAsync(userId.Value, cancellationToken);
            return Results.Ok(new { user = activation.User with { PlanCode = plan }, recoveryCodes = activation.RecoveryCodes });
        }).AddEndpointFilter(RequireCsrf).RequireAuthorization("OwnerSetup");

        group.MapPost("/mfa/recovery-codes", async (MfaCodeRequest? request, ClaimsPrincipal principal, IMfaService mfa, CancellationToken cancellationToken) =>
        {
            if (request is null || string.IsNullOrWhiteSpace(request.Code))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["code"] = ["Informe o código."] });
            }

            var userId = ReadUserId(principal);
            if (userId is null)
            {
                return Results.Unauthorized();
            }

            var codes = await mfa.RegenerateRecoveryCodesAsync(userId.Value, request.Code, cancellationToken);
            return codes is null
                ? Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: AuthService.InvalidTokenMessage)
                : Results.Ok(new { recoveryCodes = codes });
        }).AddEndpointFilter(RequireCsrf).RequireAuthorization("Owner");

        group.MapPost("/mfa/disable", async (MfaDisableRequest? request, ClaimsPrincipal principal, IMfaService mfa, HttpContext http, CancellationToken cancellationToken) =>
        {
            if (request is null || string.IsNullOrWhiteSpace(request.Password) || string.IsNullOrWhiteSpace(request.Code))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["code"] = ["Informe a senha e o código."] });
            }

            var userId = ReadUserId(principal);
            if (userId is null)
            {
                return Results.Unauthorized();
            }

            var disabled = await mfa.DisableAsync(userId.Value, request.Password, request.Code, principal.FindFirstValue(UserSessionStore.TokenClaim), ClientContextFactory.From(http), cancellationToken);
            return disabled ? Results.NoContent() : Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: AuthService.InvalidTokenMessage);
        }).AddEndpointFilter(RequireCsrf).RequireAuthorization("Owner");

        group.MapPost("/confirm-email", async (ConfirmEmailRequest? request, IAuthService auth, CancellationToken cancellationToken) =>
            await WriteAsync(request, () => auth.ConfirmEmailAsync(request!, cancellationToken), StatusCodes.Status400BadRequest))
            .AddEndpointFilter(RequireCsrf);

        group.MapPost("/resend-confirmation", async (EmailRequest? request, IAuthService auth, CancellationToken cancellationToken) =>
            await WriteAsync(request, () => auth.ResendConfirmationAsync(request!, cancellationToken), StatusCodes.Status400BadRequest))
            .AddEndpointFilter(RequireCsrf)
            .RequireRateLimiting("recovery");

        group.MapPost("/forgot-password", async (EmailRequest? request, IAuthService auth, CancellationToken cancellationToken) =>
            await WriteAsync(request, () => auth.ForgotPasswordAsync(request!, cancellationToken), StatusCodes.Status400BadRequest))
            .AddEndpointFilter(RequireCsrf)
            .RequireRateLimiting("recovery");

        group.MapPost("/reset-password", async (ResetPasswordRequest? request, IAuthService auth, CancellationToken cancellationToken) =>
            await WriteAsync(request, () => auth.ResetPasswordAsync(request!, cancellationToken), StatusCodes.Status400BadRequest))
            .AddEndpointFilter(RequireCsrf);

        group.MapGet("/google", (string? returnUrl, HttpContext http) => StartGoogle(http, returnUrl, linkUserId: null));

        group.MapPost("/google/vincular", (string? returnUrl, ClaimsPrincipal principal, HttpContext http) =>
        {
            var userId = ReadUserId(principal);
            if (userId is null)
            {
                return Task.FromResult<IResult>(Results.Unauthorized());
            }

            return StartGoogle(http, returnUrl, userId);
        }).AddEndpointFilter(RequireCsrf);
    }

    private static async Task<IResult> StartGoogle(HttpContext http, string? returnUrl, Guid? linkUserId)
    {
        var options = http.RequestServices.GetRequiredService<IOptions<AuthOptions>>().Value;
        var schemes = http.RequestServices.GetRequiredService<IAuthenticationSchemeProvider>();
        if (await schemes.GetSchemeAsync(GoogleDefaults.AuthenticationScheme) is null)
        {
            return Results.Redirect(FrontendUrl.Combine(options.FrontendBaseUrl, "/entrar?erro=google-indisponivel"));
        }

        var signIn = http.RequestServices.GetRequiredService<SignInManager<EditalizeUser>>();
        var properties = signIn.ConfigureExternalAuthenticationProperties(GoogleDefaults.AuthenticationScheme, "/api/auth/google/callback");
        properties.Items["returnUrl"] = ReturnUrl.Normalize(returnUrl);
        if (linkUserId is not null)
        {
            properties.Items["linkUserId"] = linkUserId.Value.ToString();
        }

        return Results.Challenge(properties, [GoogleDefaults.AuthenticationScheme]);
    }

    private static IResult MissingBody()
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["body"] = ["Informe os dados."]
        });
    }

    private static void IssueCsrf(HttpContext http)
    {
        var tokens = http.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(http);
        var secure = http.RequestServices.GetRequiredService<IHostEnvironment>().IsProduction();
        http.Response.Cookies.Append(
            secure ? "__Host-Editalize.Csrf" : "Editalize.Csrf",
            tokens.RequestToken ?? "",
            new CookieOptions
            {
                HttpOnly = false,
                Secure = http.Request.IsHttps || secure,
                SameSite = SameSiteMode.Lax,
                Path = "/"
            });
    }

    private static async Task<IResult> WriteAsync<T>(T? request, Func<Task<AuthOutcome>> action, int invalidStatus)
    {
        if (request is null)
        {
            return MissingBody();
        }

        return MapOutcome(await action(), invalidStatus);
    }

    private static IResult MapOutcome(AuthOutcome outcome, int invalidStatus)
    {
        return outcome.Status switch
        {
            AuthStatus.Success when outcome.User is not null => Results.Ok(outcome.User),
            AuthStatus.Success => Results.NoContent(),
            AuthStatus.Accepted => Results.Ok(new { message = AuthService.AcceptedMessage }),
            AuthStatus.TwoFactorRequired => Results.Ok(new { mfaRequired = true }),
            AuthStatus.DeliveryFailed => Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: AuthService.DeliveryFailedMessage),
            AuthStatus.ValidationFailed => Results.ValidationProblem(new Dictionary<string, string[]>(outcome.Errors ?? new Dictionary<string, string[]>())),
            _ when invalidStatus == StatusCodes.Status401Unauthorized => Results.Problem(statusCode: invalidStatus, title: AuthService.InvalidLoginMessage),
            _ => Results.Problem(statusCode: invalidStatus, title: AuthService.InvalidTokenMessage)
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

    public sealed record MfaCodeRequest(string Code);

    public sealed record MfaDisableRequest(string Password, string Code);

    private static Guid? ReadUserId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : null;
    }
}
