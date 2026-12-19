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
