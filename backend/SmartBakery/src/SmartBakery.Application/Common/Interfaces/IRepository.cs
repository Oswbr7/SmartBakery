using System.Linq.Expressions;
using SmartBakery.Domain.Common;

namespace SmartBakery.Application.Common.Interfaces;

/// <summary>
/// Repositorio genérico: las operaciones de persistencia que Application
/// necesita sin conocer EF Core. La implementación vive en Infrastructure.
/// T debe ser una entidad del dominio (tener Id).
/// </summary>
public interface IRepository<T> where T : Entity
{
    /// <param name="includes">Navegaciones a cargar junto con la entidad (ej. p =&gt; p.Category).</param>
    Task<T?> FindAsync(Guid id, CancellationToken cancellationToken = default, params Expression<Func<T, object?>>[] includes);

    Task<IReadOnlyList<T>> ListAsync(
        Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default,
        params Expression<Func<T, object?>>[] includes);

    /// <summary>Pagina resultados ordenados por <paramref name="orderBy"/>. La página empieza en 1.</summary>
    Task<(IReadOnlyList<T> Items, int TotalCount)> PageAsync<TKey>(
        Expression<Func<T, bool>>? predicate,
        Expression<Func<T, TKey>> orderBy,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default,
        bool descending = false,
        params Expression<Func<T, object?>>[] includes);

    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

    Task<int> CountAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

    void Add(T entity);

    void Update(T entity);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
