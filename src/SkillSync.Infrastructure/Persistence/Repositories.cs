using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SkillSync.Application.Abstractions;
using SkillSync.Domain.Entities;

namespace SkillSync.Infrastructure.Persistence;

public sealed class Repository<T>(AppDbContext db) : IRepository<T> where T : Entity
{
    public IQueryable<T> Query() => db.Set<T>().AsQueryable();
    public Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.Set<T>().FirstOrDefaultAsync(e => e.Id == id, ct);
    public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
        => db.Set<T>().FirstOrDefaultAsync(predicate, ct);
    public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
        => db.Set<T>().AnyAsync(predicate, ct);
    public async Task AddAsync(T entity, CancellationToken ct = default)
        => await db.Set<T>().AddAsync(entity, ct);
    public void Remove(T entity) => db.Set<T>().Remove(entity);
}

public sealed class UnitOfWork(AppDbContext db) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

/// <summary>Writes SYSTEM_LOGS rows in an independent scope so a failed
/// request transaction never takes its own error log down with it.</summary>
public sealed class SystemLogWriter(AppDbContext db) : ISystemLogWriter
{
    public async Task WriteAsync(SystemLog log, CancellationToken ct = default)
    {
        db.SystemLogs.Add(log);
        await db.SaveChangesAsync(ct);
    }
}
