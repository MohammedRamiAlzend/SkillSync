using Microsoft.EntityFrameworkCore;
using SkillSync.Domain.Entities;

namespace SkillSync.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<UserSkill> UserSkills => Set<UserSkill>();
    public DbSet<PortfolioItem> PortfolioItems => Set<PortfolioItem>();
    public DbSet<Experience> Experiences => Set<Experience>();
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Rating> Ratings => Set<Rating>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<Block> Blocks => Set<Block>();
    public DbSet<SystemLog> SystemLogs => Set<SystemLog>();
    public DbSet<MessageAttachment> MessageAttachments => Set<MessageAttachment>();
    public DbSet<AbuseFlag> AbuseFlags => Set<AbuseFlag>();
    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Username).IsUnique();
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Username).HasMaxLength(30);
            e.Property(u => u.Email).HasMaxLength(200);
            e.Property(u => u.DisplayName).HasMaxLength(100);
            e.Property(u => u.City).HasMaxLength(80);
            e.Property(u => u.Bio).HasMaxLength(1000);
            e.HasIndex(u => u.PublicSlug).IsUnique();
            e.Property(u => u.PublicSlug).HasMaxLength(40);
            e.Property(u => u.ProfessionalTitle).HasMaxLength(120);
            e.Property(u => u.Phone).HasMaxLength(30);
            e.Property(u => u.SectionOrder).HasMaxLength(120);
            e.Property(u => u.HiddenSections).HasMaxLength(120);
            e.Property(u => u.CvFileName).HasMaxLength(200);
            e.HasIndex(u => u.ModerationStatus);
            e.Property(u => u.SearchText).HasMaxLength(2000);
        });
        modelBuilder.Entity<PortfolioItem>(e =>
        {
            e.HasIndex(p => new { p.UserId, p.IsPinned, p.SortOrder });
            e.Property(p => p.Title).HasMaxLength(200);
            e.Property(p => p.Description).HasMaxLength(2000);
            e.Property(p => p.RelatedSkillIds).HasMaxLength(400);
        });
        modelBuilder.Entity<Experience>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.SortOrder });
            e.Property(x => x.Title).HasMaxLength(150);
            e.Property(x => x.Organization).HasMaxLength(150);
            e.Property(x => x.Description).HasMaxLength(2000);
        });
        modelBuilder.Entity<Skill>(e =>
        {
            e.HasIndex(s => s.NameEn).IsUnique();
            e.Property(s => s.NameAr).HasMaxLength(100);
            e.Property(s => s.NameEn).HasMaxLength(100);
            e.Property(s => s.SearchText).HasMaxLength(400);
        });
        modelBuilder.Entity<UserSkill>(e =>
        {
            e.HasIndex(us => new { us.UserId, us.SkillId, us.Direction }).IsUnique();
            e.HasIndex(us => new { us.SkillId, us.Direction });
            e.Property(us => us.IndicativePrice).HasPrecision(18, 2);
        });
        modelBuilder.Entity<ServiceRequest>(e =>
        {
            e.HasIndex(r => r.Status);
            e.HasIndex(r => r.RequesterId);
            e.HasIndex(r => r.ProviderId);
            e.Property(r => r.Title).HasMaxLength(200);
            e.Property(r => r.Description).HasMaxLength(4000);
            e.Property(r => r.BudgetAmount).HasPrecision(18, 2);
            e.Property(r => r.AgreedAmount).HasPrecision(18, 2);
            e.HasIndex(r => r.CompensationType);
            e.HasIndex(r => new { r.Status, r.OfferDeadlineUtc });
            e.HasIndex(r => new { r.RequesterId, r.CreatedAtUtc });
        });
        modelBuilder.Entity<Offer>(e =>
        {
            e.HasIndex(o => new { o.RequestId, o.ProviderId });
            e.HasIndex(o => new { o.ProviderId, o.CreatedAtUtc });
            e.Property(o => o.Message).HasMaxLength(2000);
            e.Property(o => o.PriceAmount).HasPrecision(18, 2);
            e.Property(o => o.Terms).HasMaxLength(1000);
            e.Property(o => o.ExchangeTerms).HasMaxLength(1000);
        });
        modelBuilder.Entity<Message>(e =>
        {
            e.HasIndex(m => new { m.RequestId, m.CreatedAtUtc });
            e.HasIndex(m => new { m.SenderId, m.CreatedAtUtc });
            e.Property(m => m.Body).HasMaxLength(2000);
        });
        modelBuilder.Entity<Notification>(e =>
            e.HasIndex(n => new { n.UserId, n.CreatedAtUtc }));
        modelBuilder.Entity<Rating>(e =>
        {
            e.HasIndex(r => new { r.RequestId, r.RaterId }).IsUnique();
            e.HasIndex(r => r.RateeId);
            e.Property(r => r.Comment).HasMaxLength(1000);
        });
        modelBuilder.Entity<Report>(e => e.HasIndex(r => r.Status));
        modelBuilder.Entity<Block>(e =>
            e.HasIndex(b => new { b.BlockerId, b.BlockedId }).IsUnique());
        modelBuilder.Entity<MessageAttachment>(e =>
        {
            e.HasIndex(a => a.MessageId).IsUnique();
            e.Property(a => a.FileName).HasMaxLength(200);
            e.Property(a => a.ContentType).HasMaxLength(100);
        });
        modelBuilder.Entity<AbuseFlag>(e =>
        {
            e.HasIndex(f => f.Status);
            e.HasIndex(f => new { f.UserAId, f.UserBId });
            e.Property(f => f.Kind).HasMaxLength(60);
            e.Property(f => f.Detail).HasMaxLength(1000);
        });
        modelBuilder.Entity<ExternalLogin>(e =>
        {
            e.HasIndex(l => new { l.Provider, l.ProviderUserId }).IsUnique();
            e.HasIndex(l => l.UserId);
            e.Property(l => l.Provider).HasMaxLength(30);
            e.Property(l => l.ProviderUserId).HasMaxLength(200);
            e.Property(l => l.Email).HasMaxLength(200);
        });
        modelBuilder.Entity<SystemLog>(e =>
        {
            e.ToTable("SYSTEM_LOGS");
            e.HasIndex(l => l.TimestampUtc);
            e.HasIndex(l => l.Level);
            e.Property(l => l.Message).HasMaxLength(4000);
        });
    }
}
