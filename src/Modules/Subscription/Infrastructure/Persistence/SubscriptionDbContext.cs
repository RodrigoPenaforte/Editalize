using Editalize.Modules.Subscription.Domain;
using Microsoft.EntityFrameworkCore;

namespace Editalize.Modules.Subscription.Infrastructure.Persistence;

public sealed class SubscriptionDbContext : DbContext
{
    public SubscriptionDbContext(DbContextOptions<SubscriptionDbContext> options)
        : base(options)
    {
    }

    public DbSet<Plan> Plans => Set<Plan>();

    public DbSet<UserPlan> UserPlans => Set<UserPlan>();

    public DbSet<UsageBalance> UsageBalances => Set<UsageBalance>();

    public DbSet<UsageEntry> UsageEntries => Set<UsageEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(SubscriptionModule.Schema);
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Plan>(plan =>
        {
            plan.HasKey(item => item.Id);
            plan.Property(item => item.Code).HasMaxLength(40).IsRequired();
            plan.Property(item => item.Name).HasMaxLength(80).IsRequired();
            plan.HasIndex(item => item.Code).IsUnique();
        });

        modelBuilder.Entity<UserPlan>(subscription =>
        {
            subscription.HasKey(item => item.Id);
            subscription.Property(item => item.Status).HasMaxLength(20).IsRequired();
            subscription.HasIndex(item => item.UserId).IsUnique();
        });

        modelBuilder.Entity<UsageBalance>(balance =>
        {
            balance.HasKey(item => item.Id);
            balance.Property(item => item.Resource).HasMaxLength(40).IsRequired();
            balance.HasIndex(item => new { item.UserId, item.Resource }).IsUnique();
        });

        modelBuilder.Entity<UsageEntry>(entry =>
        {
            entry.HasKey(item => item.Id);
            entry.Property(item => item.Resource).HasMaxLength(40).IsRequired();
            entry.HasIndex(item => new { item.UserId, item.Resource, item.OccurredAt });
        });
    }
}
