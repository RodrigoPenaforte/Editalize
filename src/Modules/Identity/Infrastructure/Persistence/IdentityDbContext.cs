using Editalize.Modules.Identity.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Editalize.Modules.Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext : IdentityDbContext<EditalizeUser, IdentityRole<Guid>, Guid>
{
    public IdentityDbContext(DbContextOptions<IdentityDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema(IdentityModule.Schema);
        base.OnModelCreating(builder);

        builder.Entity<EditalizeUser>(user =>
        {
            user.Property(item => item.DisplayName).HasMaxLength(100).IsRequired();
            // Uma exclusão futura libera o endereço ao gravar NormalizedEmail nulo e trocar o UserName.
            // A linha permanece. O filtro é o que permite reutilizar o e-mail.
            user.HasIndex(item => item.NormalizedEmail)
                .IsUnique()
                .HasDatabaseName("EmailIndex")
                .HasFilter("[NormalizedEmail] IS NOT NULL");
        });

        builder.Entity<UserSession>(session =>
        {
            session.ToTable("UserSessions");
            session.HasKey(item => item.Id);
            session.Property(item => item.TokenHash).HasColumnType("binary(32)").IsRequired();
            session.Property(item => item.UserAgent).HasMaxLength(256);
            session.Property(item => item.IpAddress).HasMaxLength(64);
            session.HasIndex(item => item.TokenHash).IsUnique();
            session.HasIndex(item => item.UserId);
        });
    }
}
