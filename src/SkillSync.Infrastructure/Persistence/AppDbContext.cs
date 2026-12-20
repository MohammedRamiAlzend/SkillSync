using Microsoft.EntityFrameworkCore;
using SkillSync.Domain.Entities;

namespace SkillSync.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<UserSkill> UserSkills => Set<UserSkill>();
    public DbSet<PortfolioItem> PortfolioItems => Set<PortfolioItem>();
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Rating> Ratings => Set<Rating>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<Block> Blocks => Set<Block>();
    public DbSet<SystemLog> SystemLogs => Set<SystemLog>();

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
        });
        modelBuilder.Entity<Skill>(e =>
        {
            e.HasIndex(s => s.NameEn).IsUnique();
            e.Property(s => s.NameAr).HasMaxLength(100);
            e.Property(s => s.NameEn).HasMaxLength(100);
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
        });
        modelBuilder.Entity<Offer>(e =>
        {
            e.HasIndex(o => new { o.RequestId, o.ProviderId });
            e.Property(o => o.Message).HasMaxLength(2000);
            e.Property(o => o.PriceAmount).HasPrecision(18, 2);
        });
        modelBuilder.Entity<Message>(e =>
        {
            e.HasIndex(m => new { m.RequestId, m.CreatedAtUtc });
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
        modelBuilder.Entity<SystemLog>(e =>
        {
            e.ToTable("SYSTEM_LOGS");
            e.HasIndex(l => l.TimestampUtc);
            e.HasIndex(l => l.Level);
            e.Property(l => l.Message).HasMaxLength(4000);
        });
    }
}
