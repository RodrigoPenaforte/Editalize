using Editalize.Shared.Kernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Editalize.Modules.Concursos.Infrastructure.Persistence;

public sealed class ConcursosDbContextFactory : IDesignTimeDbContextFactory<ConcursosDbContext>
{
    public ConcursosDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__EditalizeDb")
            ?? "Server=localhost;Database=EditalizeDb;Trusted_Connection=True;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<ConcursosDbContext>()
            .UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", ConcursosModule.Schema))
            .Options;

        return new ConcursosDbContext(options);
    }
}
