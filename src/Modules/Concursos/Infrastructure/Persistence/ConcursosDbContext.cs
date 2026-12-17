using Microsoft.EntityFrameworkCore;

namespace Editalize.Modules.Concursos.Infrastructure.Persistence;

public sealed class ConcursosDbContext : DbContext
{
    public ConcursosDbContext(DbContextOptions<ConcursosDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(ConcursosModule.Schema);
        base.OnModelCreating(modelBuilder);
    }
}
