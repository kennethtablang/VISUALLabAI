using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VISUALLabAI.Domain.Ai;
using VISUALLabAI.Domain.Catalog;
using VISUALLabAI.Domain.Classes;
using VISUALLabAI.Infrastructure.Identity;

namespace VISUALLabAI.Infrastructure.Persistence;

public class VisuaLabDbContext(DbContextOptions<VisuaLabDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<int>, int>(options)
{
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<TopicGroup> TopicGroups => Set<TopicGroup>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<Scenario> Scenarios => Set<Scenario>();
    public DbSet<Section> Sections => Set<Section>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();

    public DbSet<AiProvider> AiProviders => Set<AiProvider>();
    public DbSet<AiModel> AiModels => Set<AiModel>();
    public DbSet<AiSettings> AiSettings => Set<AiSettings>();
    public DbSet<AiPromptTemplate> AiPromptTemplates => Set<AiPromptTemplate>();
    public DbSet<AiResponseCache> AiResponseCache => Set<AiResponseCache>();
    public DbSet<AiRequestLog> AiRequestLogs => Set<AiRequestLog>();
    public DbSet<AiUserQuota> AiUserQuotas => Set<AiUserQuota>();
    public DbSet<AiFeedback> AiFeedback => Set<AiFeedback>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b); // Identity tables

        b.Entity<AppUser>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(150);
            e.Property(x => x.StudentNo).HasMaxLength(30);
            e.Property(x => x.PreferredLanguage).HasMaxLength(8);
            e.Property(x => x.ExplanationLevel).HasMaxLength(16);
            // Not a foreign key: a deleted model simply stops being honoured.
            e.Property(x => x.PreferredAiModelId);
        });

        b.Entity<Subject>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();                       // DR-01
            e.Property(x => x.Slug).HasMaxLength(80);
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.ShortName).HasMaxLength(60);
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property(x => x.Caption).HasMaxLength(120);
            e.Property(x => x.IconKey).HasMaxLength(40);
            e.HasMany(x => x.Groups).WithOne(x => x.Subject!).HasForeignKey(x => x.SubjectId);
        });

        b.Entity<TopicGroup>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
            e.HasMany(x => x.Topics).WithOne(x => x.TopicGroup!).HasForeignKey(x => x.TopicGroupId);
        });

        b.Entity<Topic>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();                       // DR-01
            e.Property(x => x.Slug).HasMaxLength(120);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Summary).HasMaxLength(300);
            e.Property(x => x.VisualizerKey).HasMaxLength(80);
            e.Property(x => x.Keywords).HasMaxLength(400);
            e.Property(x => x.Priority).HasColumnType("char(1)");
            e.HasMany(x => x.Scenarios).WithOne(x => x.Topic!).HasForeignKey(x => x.TopicId);
        });

        b.Entity<Scenario>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
        });

        b.Entity<Section>(e =>
        {
            e.HasIndex(x => x.JoinCode).IsUnique();                   // DR-01
            e.Property(x => x.JoinCode).HasMaxLength(12);
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.SchoolYear).HasMaxLength(20);
            e.Property(x => x.Term).HasMaxLength(30);
            e.HasOne(x => x.Subject).WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.InstructorId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Enrollments).WithOne(x => x.Section!).HasForeignKey(x => x.SectionId);
        });

        b.Entity<Enrollment>(e =>
        {
            e.HasKey(x => new { x.SectionId, x.StudentId });
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.StudentId);
        });

        ConfigureAi(b);
    }

    private static void ConfigureAi(ModelBuilder b)
    {
        b.Entity<AiProvider>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.ApiStyle).HasMaxLength(40);
            e.Property(x => x.BaseUrl).HasMaxLength(300);
            e.Property(x => x.ApiKeySecretRef).HasMaxLength(120);
            e.Property(x => x.ResetTimeZone).HasMaxLength(64);
            e.HasMany(x => x.Models).WithOne(x => x.Provider!).HasForeignKey(x => x.AiProviderId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AiModel>(e =>
        {
            e.HasIndex(x => new { x.AiProviderId, x.ModelKey }).IsUnique();   // DR-07
            e.Property(x => x.ModelKey).HasMaxLength(120);
            e.Property(x => x.DisplayName).HasMaxLength(120);
        });

        b.Entity<AiSettings>(e =>
        {
            e.Property(x => x.QuotaTimeZone).HasMaxLength(64);
            e.Property(x => x.PseudonymSalt).HasMaxLength(64);
        });

        b.Entity<AiPromptTemplate>(e =>
        {
            e.HasIndex(x => new { x.TemplateKey, x.Version }).IsUnique();
            e.Property(x => x.TemplateKey).HasMaxLength(60);
        });

        b.Entity<AiResponseCache>(e =>
        {
            e.ToTable("AiResponseCache");
            e.HasIndex(x => x.CacheKey).IsUnique();                           // DR-01
            e.Property(x => x.CacheKey).HasMaxLength(64).IsFixedLength();
            e.Property(x => x.TopicKey).HasMaxLength(80);
            e.Property(x => x.ProviderName).HasMaxLength(80);
            e.Property(x => x.ModelKey).HasMaxLength(120);
            e.HasOne<AiPromptTemplate>().WithMany().HasForeignKey(x => x.AiPromptTemplateId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AiRequestLog>(e =>
        {
            e.HasIndex(x => x.CreatedAt);                                     // DR-06
            e.HasIndex(x => new { x.AiModelId, x.CreatedAt });               // DR-06
            e.Property(x => x.UserPseudoId).HasMaxLength(32);
            e.Property(x => x.TemplateKey).HasMaxLength(60);
            e.Property(x => x.TopicKey).HasMaxLength(80);
            e.Property(x => x.ProviderName).HasMaxLength(80);
            e.Property(x => x.ModelKey).HasMaxLength(120);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.Error).HasMaxLength(400);
        });

        b.Entity<AiUserQuota>(e =>
        {
            e.HasKey(x => new { x.UserId, x.QuotaDate });                     // DR-03
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AiFeedback>(e =>
        {
            e.HasIndex(x => new { x.AiResponseCacheId, x.UserId }).IsUnique();
            e.Property(x => x.Comment).HasMaxLength(500);
            e.HasOne<AiResponseCache>().WithMany().HasForeignKey(x => x.AiResponseCacheId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
