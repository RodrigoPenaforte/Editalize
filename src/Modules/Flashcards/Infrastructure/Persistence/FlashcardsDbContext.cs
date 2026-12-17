using Microsoft.EntityFrameworkCore;

namespace Editalize.Modules.Flashcards.Infrastructure.Persistence;

public sealed class FlashcardsDbContext : DbContext
{
    public FlashcardsDbContext(DbContextOptions<FlashcardsDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(FlashcardsModule.Schema);
        base.OnModelCreating(modelBuilder);
    }
}
