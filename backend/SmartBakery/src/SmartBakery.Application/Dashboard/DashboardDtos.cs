namespace SmartBakery.Application.Dashboard;

/// <summary>KPIs principales (Docs/Api.md §30).</summary>
public sealed record DashboardSummaryDto(
    int SalesToday,
    decimal RevenueToday,
    int SalesThisMonth,
    decimal RevenueThisMonth,
    int ActiveProducts);

/// <summary>Ventas agrupadas por día (Docs/Api.md §31).</summary>
public sealed record SalesOverTimePointDto(DateOnly Date, int Quantity, decimal Revenue);

/// <summary>Productos con mayor cantidad vendida (Docs/Api.md §32).</summary>
public sealed record TopProductDto(Guid ProductId, string ProductName, int QuantitySold);

/// <summary>Ventas agrupadas por categoría (Docs/Api.md §33).</summary>
public sealed record SalesByCategoryDto(Guid CategoryId, string CategoryName, int QuantitySold, decimal Revenue);
