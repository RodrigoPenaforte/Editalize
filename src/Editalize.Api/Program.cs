using System.Threading.RateLimiting;
using Editalize.Api.Accounts;
using Editalize.Api.Admin;
using Editalize.Api.Auth;
using Editalize.Api.Concursos;
using Editalize.Api.Errors;
using Editalize.Api.Health;
using Editalize.Modules.Concursos.Application;
using Editalize.Modules.Identity.Application;
using Editalize.Modules.Identity.Domain;
using Editalize.Modules.Audit.Infrastructure;
using Editalize.Modules.Concursos.Infrastructure;
using Editalize.Modules.Documents.Infrastructure;
using Editalize.Modules.Flashcards.Infrastructure;
using Editalize.Modules.Identity.Infrastructure;
using Editalize.Modules.Subscription.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console());

    builder.Services.AddIdentityModule(builder.Configuration, builder.Environment);
    builder.Services.AddConcursosModule(builder.Configuration);
    builder.Services.AddDocumentsModule(builder.Configuration);
    builder.Services.AddFlashcardsModule(builder.Configuration);
    builder.Services.AddSubscriptionModule(builder.Configuration);
    builder.Services.AddAuditModule(builder.Configuration);
    builder.Services.AddScoped<IContestQuota, ContestQuotaGate>();
    builder.Services.AddScoped<INewAccountStep, FreePlanAccountStep>();
    builder.Services.AddScoped<ISecurityAudit, SecurityAuditAdapter>();
    builder.Services.AddScoped<AdminUserService>();
    builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationMiddlewareResultHandler, AdminAccessResultHandler>();

    builder.Services.AddAuthorization(options =>
    {
        options.AddPolicy("Owner", policy => policy.RequireRole(Roles.Owner).RequireClaim(AuthClaims.Amr, AuthClaims.Mfa));
        options.AddPolicy("OwnerSetup", policy => policy.RequireRole(Roles.Owner));
    });
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    builder.Services.AddProblemDetails();

    builder.Services.AddHealthChecks()
        .AddCheck("live", () => HealthCheckResult.Healthy(), tags: ["live"])
        .AddCheck<SqlServerHealthCheck>("sqlserver", tags: ["ready"]);

    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("Frontend", policy =>
        {
            if (allowedOrigins.Length == 0)
            {
                return;
            }

            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        });
    });

    var secureCookies = builder.Environment.IsProduction();
    builder.Services.AddAntiforgery(options =>
    {
        options.HeaderName = "X-XSRF-TOKEN";
        options.Cookie.Name = secureCookies ? "__Host-Editalize.Antiforgery" : "Editalize.Antiforgery";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = secureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.Path = "/";
    });

    var loginPerMinute = builder.Configuration.GetValue("AuthLimits:LoginPerMinute", 10);
    var registerPerHour = builder.Configuration.GetValue("AuthLimits:RegisterPerHour", 5);
    var recoveryPerHour = builder.Configuration.GetValue("AuthLimits:RecoveryPerHour", 5);
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy("login", http => FixedWindow(http, loginPerMinute, TimeSpan.FromMinutes(1)));
        options.AddPolicy("register", http => FixedWindow(http, registerPerHour, TimeSpan.FromHours(1)));
        options.AddPolicy("recovery", http => FixedWindow(http, recoveryPerHour, TimeSpan.FromHours(1)));
        options.AddPolicy("catalog", http => FixedWindow(http, 60, TimeSpan.FromMinutes(1)));
    });

    if (builder.Environment.IsDevelopment())
    {
        builder.Services.AddOpenApi();
    }

    var app = builder.Build();

    if (args.Contains("owner-init"))
    {
        await using var scope = app.Services.CreateAsyncScope();
        Environment.ExitCode = await OwnerBootstrap.RunAsync(scope.ServiceProvider, CancellationToken.None);
        return;
    }

    if (args.Contains("catalog-import"))
    {
        Environment.ExitCode = await CatalogEndpoints.ImportAsync(app.Services, CancellationToken.None);
        return;
    }

    app.UseExceptionHandler();
    app.UseSerilogRequestLogging(options =>
    {
        options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} respondeu {StatusCode} em {Elapsed:0.0000} ms";
    });
    app.UseCors("Frontend");
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }

    app.MapHealthChecks("/health/live", new HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains("live")
    });

    app.MapHealthChecks("/health/ready", new HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains("ready")
    });

    app.MapAuthEndpoints();
    app.MapAdminEndpoints();
    app.MapContestEndpoints();
    app.MapCatalogEndpoints();

    app.Run();
}
catch (Exception exception)
{
    Log.Fatal(exception, "A API encerrou durante a inicialização.");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

static RateLimitPartition<string> FixedWindow(HttpContext http, int permitLimit, TimeSpan window)
{
    var key = http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";
    return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = permitLimit,
        Window = window,
        QueueLimit = 0
    });
}

public partial class Program;
