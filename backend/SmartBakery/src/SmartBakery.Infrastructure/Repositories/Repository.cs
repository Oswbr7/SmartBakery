using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Common;
using SmartBakery.Infrastructure.Persistence;

namespace SmartBakery.Infrastructure.Repositories;

/// <summary>
/// Implementación EF Core del repositorio genérico. Application solo conoce
/// IRepository&lt;T&gt;; aquí viven los detalles de EF (includes, AsNoTracking,
/// paginación con Skip/Take).
/// </summary>
public sealed class Repository<T>(AppDbContext context) : IRepository<T> where T : Entity
{
    private DbSet<T> Set => context.Set<T>();

    public async Task<T?> FindAsync(Guid id, CancellationToken cancellationToken = default, params Expression<Func<T, object?>>[] includes) =>
        await WithIncludes(Set, includes).FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task<IReadOnlyList<T>> ListAsync(
        Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default,
        params Expression<Func<T, object?>>[] includes)
    {
        var query = WithIncludes(Set.AsNoTracking(), includes);
        if (predicate is not null)
            query = query.Where(predicate);

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<T> Items, int TotalCount)> PageAsync<TKey>(
        Expression<Func<T, bool>>? predicate,
        Expression<Func<T, TKey>> orderBy,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default,
        bool descending = false,
        params Expression<Func<T, object?>>[] includes)
    {
        var query = WithIncludes(Set.AsNoTracking(), includes);
        if (predicate is not null)
            query = query.Where(predicate);

        var totalCount = await query.CountAsync(cancellationToken);

        query = descending ? query.OrderByDescending(orderBy) : query.OrderBy(orderBy);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default) =>
        await Set.AnyAsync(predicate, cancellationToken);

    public async Task<int> CountAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default) =>
        await Set.CountAsync(predicate, cancellationToken);

    public void Add(T entity) => Set.Add(entity);

    public void Update(T entity) => Set.Update(entity);

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);

    // Las consultas de solo lectura usan AsNoTracking; las escrituras usan el
    // Set directo para que EF rastree los cambios hasta SaveChanges.
    private static IQueryable<T> WithIncludes(IQueryable<T> query, Expression<Func<T, object?>>[] includes)
    {
        foreach (var include in includes)
            query = query.Include(include);

        return query;
    }
}
