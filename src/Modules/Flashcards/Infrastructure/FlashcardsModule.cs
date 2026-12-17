using Editalize.Modules.Flashcards.Infrastructure.Persistence;
using Editalize.Shared.Kernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Editalize.Modules.Flashcards.Infrastructure;

public static class FlashcardsModule
{
    public const string Schema = "flashcards";

    public static IServiceCollection AddFlashcardsModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStrings.EditalizeDb);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return services;
        }

        services.AddDbContext<FlashcardsDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", Schema)));

        return services;
    }
}
