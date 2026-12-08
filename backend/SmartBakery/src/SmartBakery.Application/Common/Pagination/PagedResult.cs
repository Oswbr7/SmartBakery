namespace SmartBakery.Application.Common.Pagination;

/// <summary>
/// Resultado paginado estándar para listados. El frontend usa TotalPages
/// y TotalItems para construir los controles de paginación.
/// </summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalItems)
{
    public int TotalPages => (int)Math.Ceiling(TotalItems / (double)PageSize);
}
