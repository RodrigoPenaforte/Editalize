using Microsoft.EntityFrameworkCore;

namespace Editalize.Modules.Documents.Infrastructure.Persistence;

public sealed class DocumentsDbContext : DbContext
{
    public DocumentsDbContext(DbContextOptions<DocumentsDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(DocumentsModule.Schema);
        base.OnModelCreating(modelBuilder);
    }
}
