using System.Linq.Expressions;
using SkillSync.Domain.Entities;

namespace SkillSync.Application.Abstractions;

/// <summary>Generic repository port; implemented by Infrastructure over EF Core.</summary>
public interface IRepository<T> where T : Entity
{
    IQueryable<T> Query();
    Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    Task AddAsync(T entity, CancellationToken ct = default);
    void Remove(T entity);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public interface IJwtTokenService
{
    string CreateToken(User user, IReadOnlyCollection<string> actions);
}

public interface IClock
{
    DateTime UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}

/// <summary>Writes to the SYSTEM_LOGS table. Never receives bodies/passwords/tokens.</summary>
public interface ISystemLogWriter
{
    Task WriteAsync(SystemLog log, CancellationToken ct = default);
}

/// <summary>Data the ATS CV is generated from — profile data only, contact
/// details included only when the owner enabled showing them.</summary>
public sealed record CvData(
    string DisplayName, string ProfessionalTitle, string City, string PublicSlug,
    string? Email, string? Phone, string Summary,
    IReadOnlyList<string> Skills, IReadOnlyList<CvExperience> Experiences,
    IReadOnlyList<CvWork> Works, double AverageRating, int RatingsCount, int CompletedCount);
public sealed record CvExperience(string Title, string Organization, string Location,
    string Period, string Description);
public sealed record CvWork(string Title, string Description, string LinkUrl);

/// <summary>Generates an ATS-friendly CV (plain text layer, standard headings,
/// no tables, no images) as PDF and editable Word.</summary>
public interface ICvGenerator
{
    byte[] GeneratePdf(CvData data);
    byte[] GenerateDocx(CvData data);
}

/// <summary>Pushes a notification to the user's live SignalR connection.
/// Implemented in the Api layer over the hub; no-op when nobody is connected.</summary>
public interface IRealtimeNotifier
{
    Task NotifyUserAsync(Guid userId, string kind, string title, string body,
        Guid? relatedRequestId, CancellationToken ct = default);
}

/// <summary>
/// External e-mail alerts (new offer, new message). Provider abstraction
/// settled 2026-12-20: an explicit Unconfigured implementation that reports
/// "not sent" loudly, and a DevSimulation implementation refused outside
/// Development. No real keys in the repository; a real provider is wired
/// from configuration when deployment happens (deferred by Rami).
/// Returns true only when the message was actually handed to a provider.
/// </summary>
public interface IExternalEmailNotifier
{
    string ProviderName { get; }
    Task<bool> SendAsync(string toEmail, string subject, string body,
        CancellationToken ct = default);
}

/// <summary>Identity returned by an external OAuth provider after the code
/// exchange. Email is trusted for account linking only when verified.</summary>
public sealed record ExternalIdentity(
    string ProviderUserId, string? Email, bool EmailVerified,
    string? DisplayName, string? UsernameHint);

/// <summary>
/// External sign-in provider (Google/GitHub OAuth, settled 2026-12-21).
/// Client id/secret come from configuration/environment only. When they are
/// absent the provider is explicitly Unconfigured (IsConfigured = false) and
/// the UI hides its button. A Development-only simulation may stand in for
/// local testing and is refused outside Development at startup.
/// </summary>
public interface IExternalAuthProvider
{
    /// <summary>"google" or "github".</summary>
    string Name { get; }
    bool IsConfigured { get; }
    string BuildAuthorizeUrl(string state, string redirectUri);
    Task<ExternalIdentity?> ExchangeCodeAsync(
        string code, string redirectUri, CancellationToken ct = default);
}
