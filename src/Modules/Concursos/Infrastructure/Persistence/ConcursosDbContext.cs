using Editalize.Modules.Concursos.Domain;
using Microsoft.EntityFrameworkCore;

namespace Editalize.Modules.Concursos.Infrastructure.Persistence;

public sealed class ConcursosDbContext : DbContext
{
    public ConcursosDbContext(DbContextOptions<ConcursosDbContext> options)
        : base(options)
    {
    }

    public DbSet<Contest> Contests => Set<Contest>();

    public DbSet<Opportunity> Opportunities => Set<Opportunity>();

    public DbSet<OpportunitySource> OpportunitySources => Set<OpportunitySource>();

    public DbSet<OpportunityImport> OpportunityImports => Set<OpportunityImport>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(ConcursosModule.Schema);
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Contest>(contest =>
        {
            contest.HasKey(item => item.Id);
            contest.Property(item => item.Name).HasMaxLength(ContestRules.NameMaxLength).IsRequired();
            contest.Property(item => item.Institution).HasMaxLength(ContestRules.InstitutionMaxLength);
            contest.Property(item => item.Board).HasMaxLength(ContestRules.BoardMaxLength);
            contest.Property(item => item.Role).HasMaxLength(ContestRules.RoleMaxLength);
            contest.Property(item => item.Region).HasMaxLength(ContestRules.RegionMaxLength);
            contest.Property(item => item.Notes).HasMaxLength(ContestRules.NotesMaxLength);
            contest.Property(item => item.ExamDate).HasColumnType("date");
            contest.Property(item => item.Situation).HasConversion<string>().HasMaxLength(32).IsRequired();
            contest.HasIndex(item => new { item.OwnerId, item.ArchivedAt, item.UpdatedAt });
            contest.HasIndex(item => new { item.OwnerId, item.CatalogOpportunityId })
                .IsUnique()
                .HasFilter("[CatalogOpportunityId] IS NOT NULL");
            contest.ToTable(table => table.HasCheckConstraint(
                "CK_Contests_Situation",
                "[Situation] IN ('Preparing', 'RegistrationOpen', 'WaitingExam', 'ExamDone', 'Closed')"));
        });

        modelBuilder.Entity<Opportunity>(entity =>
        {
            entity.ToTable("Opportunities");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Institution).HasMaxLength(300);
            entity.Property(item => item.Acronym).HasMaxLength(40);
            entity.Property(item => item.Sphere).HasMaxLength(80);
            entity.Property(item => item.State).HasMaxLength(8);
            entity.Property(item => item.City).HasMaxLength(160);
            entity.Property(item => item.Region).HasMaxLength(20);
            entity.Property(item => item.Board).HasMaxLength(200);
            entity.Property(item => item.NoticeNumber).HasMaxLength(80);
            entity.Property(item => item.StatusHint).HasMaxLength(20);
            entity.Property(item => item.Education).HasMaxLength(400);
            entity.Property(item => item.NoticeUrl).HasMaxLength(4000);
            entity.Property(item => item.SearchText).HasMaxLength(900);
            entity.Property(item => item.MatchKey).HasMaxLength(600);
            entity.Property(item => item.SalaryMin).HasPrecision(12, 2);
            entity.Property(item => item.SalaryMax).HasPrecision(12, 2);
            entity.Property(item => item.FeeMin).HasPrecision(12, 2);
            entity.Property(item => item.FeeMax).HasPrecision(12, 2);
            entity.HasIndex(item => item.MatchKey);
            entity.HasIndex(item => item.State);
            entity.HasIndex(item => item.Board);
            entity.HasIndex(item => item.Year);
            entity.HasMany(item => item.Sources).WithOne().HasForeignKey(source => source.OpportunityId).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(item => item.Sources).HasField("_sources").UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<OpportunitySource>(entity =>
        {
            entity.ToTable("OpportunitySources");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.SourceCode).HasMaxLength(20);
            entity.Property(item => item.SourceKey).HasMaxLength(500);
            entity.Property(item => item.Institution).HasMaxLength(300);
            entity.Property(item => item.Acronym).HasMaxLength(40);
            entity.Property(item => item.Sphere).HasMaxLength(80);
            entity.Property(item => item.State).HasMaxLength(8);
            entity.Property(item => item.City).HasMaxLength(160);
            entity.Property(item => item.Board).HasMaxLength(200);
            entity.Property(item => item.NoticeNumber).HasMaxLength(80);
            entity.Property(item => item.StatusHint).HasMaxLength(20);
            entity.Property(item => item.Education).HasMaxLength(400);
            entity.Property(item => item.NoticeUrl).HasMaxLength(4000);
            entity.Property(item => item.RecordUrl).HasMaxLength(4000);
            entity.Property(item => item.HomeUrl).HasMaxLength(300);
            entity.Property(item => item.License).HasMaxLength(40);
            entity.Property(item => item.SalaryMin).HasPrecision(12, 2);
            entity.Property(item => item.SalaryMax).HasPrecision(12, 2);
            entity.Property(item => item.FeeMin).HasPrecision(12, 2);
            entity.Property(item => item.FeeMax).HasPrecision(12, 2);
            entity.HasIndex(item => new { item.SourceCode, item.SourceKey }).IsUnique();
        });

        modelBuilder.Entity<OpportunityImport>(entity =>
        {
            entity.ToTable("OpportunityImports");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.SourceCode).HasMaxLength(20);
            entity.Property(item => item.Error).HasMaxLength(500);
            entity.HasIndex(item => item.FinishedAt);
        });
    }
}
