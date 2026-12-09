// Contratos de los endpoints /api/v1/dashboard/* (Docs/Api.md §30-33).

export interface DashboardSummaryDto {
  salesToday: number
  revenueToday: number
  salesThisMonth: number
  revenueThisMonth: number
  activeProducts: number
}

export interface SalesOverTimePointDto {
  /** DateOnly serializado como "AAAA-MM-DD". */
  date: string
  quantity: number
  revenue: number
}

export interface TopProductDto {
  productId: string
  productName: string
  quantitySold: number
}

export interface SalesByCategoryDto {
  categoryId: string
  categoryName: string
  quantitySold: number
  revenue: number
}
