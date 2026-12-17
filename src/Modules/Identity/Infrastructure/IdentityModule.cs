using Editalize.Modules.Identity.Application;
using FluentValidation;
using Editalize.Modules.Identity.Infrastructure.Auth;
using Editalize.Modules.Identity.Infrastructure.Email;
using Editalize.Modules.Identity.Infrastructure.Persistence;
using Editalize.Modules.Identity.Infrastructure.Sessions;
using Editalize.Shared.Kernel;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Editalize.Modules.Identity.Infrastructure;

public static class IdentityModule
{
    public const string Schema = "identity";

    public static IServiceCollection AddIdentityPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStrings.EditalizeDb);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return services;
        }

        services.AddDbContext<IdentityDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", Schema)));

        return services;
    }

    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddIdentityPersistence(configuration);
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString(ConnectionStrings.EditalizeDb)))
        {
            services.AddAuthentication();
            return services;
        }

        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.AddMemoryCache();
        services.AddHttpContextAccessor();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IUserSessionStore, UserSessionStore>();
        services.AddScoped<NoOpNewAccountStep>();
        services.AddScoped<INewAccountStep>(provider => provider.GetRequiredService<NoOpNewAccountStep>());
        services.AddScoped<NoOpSecurityAudit>();
        services.AddScoped<ISecurityAudit>(provider => provider.GetRequiredService<NoOpSecurityAudit>());
        services.AddScoped<EmailAttemptLimiter>();
        services.AddScoped<IValidator<RegisterRequest>, RegisterRequestValidator>();
        services.AddScoped<IValidator<LoginRequest>, LoginRequestValidator>();
        services.AddScoped<IValidator<EmailRequest>, EmailRequestValidator>();
        services.AddScoped<IValidator<ConfirmEmailRequest>, ConfirmEmailRequestValidator>();
        services.AddScoped<IValidator<ResetPasswordRequest>, ResetPasswordRequestValidator>();
        services.AddSingleton<IDisposableDomainList>(provider => DisposableDomainList.Load(
            provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailOptions>>().Value,
            provider.GetRequiredService<ILogger<DisposableDomainList>>()));
        services.AddSingleton(provider =>
        {
            var emailOptions = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailOptions>>().Value;
            return EmailAddressRules.ForEnvironment(
                environment.IsProduction(),
                emailOptions.AllowTestAddresses,
                provider.GetRequiredService<IDisposableDomainList>());
        });
        services.AddScoped<AuthService>();
        services.AddScoped<IAuthService>(provider => provider.GetRequiredService<AuthService>());
        services.AddScoped<IMfaService>(provider => provider.GetRequiredService<AuthService>());
        services.AddScoped<SessionCookieEvents>();
        services.AddScoped<GoogleLoginEvents>();
        RegisterEmailSender(services, configuration);

        services.AddIdentity<EditalizeUser, IdentityRole<Guid>>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = environment.IsProduction();
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequiredUniqueChars = 4;
            })
            .AddEntityFrameworkStores<IdentityDbContext>()
            .AddDefaultTokenProviders();

        var secure = environment.IsProduction();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = secure ? "__Host-Editalize.Session" : "Editalize.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = secure ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.Path = "/";
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.SlidingExpiration = true;
            options.EventsType = typeof(SessionCookieEvents);
        });

        services.ConfigureExternalCookie(options =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = secure ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        });

        var clientId = configuration["Authentication:Google:ClientId"];
        var clientSecret = configuration["Authentication:Google:ClientSecret"];
        if (!string.IsNullOrWhiteSpace(clientId) && !string.IsNullOrWhiteSpace(clientSecret))
        {
            services.AddAuthentication()
                .AddGoogle(options =>
                {
                    options.ClientId = clientId;
                    options.ClientSecret = clientSecret;
                    options.CallbackPath = "/api/auth/google/callback";
                    options.SignInScheme = IdentityConstants.ExternalScheme;
                    options.EventsType = typeof(GoogleLoginEvents);
                    options.CorrelationCookie.HttpOnly = true;
                    options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                    options.CorrelationCookie.SecurePolicy = secure ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
                });
        }

        return services;
    }

    private static void RegisterEmailSender(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        var provider = configuration["Email:Provider"];
        if (string.Equals(provider, "Mailpit", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEmailSender, MailpitEmailSender>();
            return;
        }

        if (string.Equals(provider, "Capture", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEmailSender, CaptureEmailSender>();
            return;
        }

        services.AddHttpClient<IEmailSender, BrevoEmailSender>((providerServices, client) =>
        {
            var options = providerServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailOptions>>().Value;
            client.BaseAddress = new Uri(options.Brevo.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(15);
        });
    }
}
