using Editalize.Modules.Subscription.Application;
using Editalize.Modules.Subscription.Infrastructure.Persistence;
using Editalize.Shared.Kernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Editalize.Modules.Subscription.Infrastructure;

public static class SubscriptionModule
{
    public const string Schema = "subscription";

    public static IServiceCollection AddSubscriptionModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStrings.EditalizeDb);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return services;
        }

        services.AddDbContext<SubscriptionDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", Schema)));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IFreePlanAssignment, FreePlanAssignment>();

        return services;
    }
}
