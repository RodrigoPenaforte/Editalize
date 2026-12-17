using Editalize.Modules.Audit.Domain;
using Microsoft.EntityFrameworkCore;

namespace Editalize.Modules.Audit.Infrastructure.Persistence;

public sealed class AuditDbContext : DbContext
{
    public AuditDbContext(DbContextOptions<AuditDbContext> options)
        : base(options)
    {
    }

    public DbSet<AuditEntry> Entries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(AuditModule.Schema);
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AuditEntry>(entry =>
        {
            entry.ToTable("Entries");
            entry.HasKey(item => item.Id);
            entry.Property(item => item.Action).HasMaxLength(80).IsRequired();
            entry.Property(item => item.Resource).HasMaxLength(80).IsRequired();
            entry.Property(item => item.Result).HasMaxLength(40).IsRequired();
            entry.HasIndex(item => item.OccurredAt);
        });
    }
}
