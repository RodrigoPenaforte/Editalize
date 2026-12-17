using Editalize.Modules.Concursos.Application;
using Editalize.Modules.Concursos.Infrastructure.Catalog;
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
        services.AddSingleton(TimeProvider.System);
        services.Configure<CatalogOptions>(configuration.GetSection(CatalogOptions.SectionName));
        services.AddHttpClient("catalog", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Editalize/1.0");
        });
        services.AddScoped<IContestMaterialGuard, NoContestMaterials>();
        services.AddScoped<IContestService, ContestService>();
        services.AddScoped<IOpportunityCatalog, OpportunitySearchService>();
        services.AddScoped<IOpportunityImport, OpportunityImportService>();

        return services;
    }
}
