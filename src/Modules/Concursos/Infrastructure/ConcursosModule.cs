using Editalize.Modules.Concursos.Infrastructure.Persistence;
using Editalize.Shared.Kernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Editalize.Modules.Concursos.Infrastructure;

public static class ConcursosModule
{
    public const string Schema = "concursos";

    public static IServiceCollection AddConcursosModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStrings.EditalizeDb);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return services;
        }

        services.AddDbContext<ConcursosDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", Schema)));

        return services;
    }
}
