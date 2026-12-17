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
    }
}
