import { api } from '@/lib/api'
import type {
  DashboardSummaryDto,
  SalesByCategoryDto,
  SalesOverTimePointDto,
  TopProductDto,
} from '@/types/dashboard'

interface RangeParams {
  from: string
  to: string
}

export const dashboardService = {
  async getSummary(): Promise<DashboardSummaryDto> {
    const { data } = await api.get<DashboardSummaryDto>('/api/v1/dashboard/summary')
    return data
  },

  async getSalesOverTime(params: RangeParams): Promise<SalesOverTimePointDto[]> {
    const { data } = await api.get<SalesOverTimePointDto[]>('/api/v1/dashboard/sales-over-time', { params })
    return data
  },

  async getTopProducts(params: RangeParams, limit = 5): Promise<TopProductDto[]> {
    const { data } = await api.get<TopProductDto[]>('/api/v1/dashboard/top-products', {
      params: { ...params, limit },
    })
    return data
  },

  async getSalesByCategory(params: RangeParams): Promise<SalesByCategoryDto[]> {
    const { data } = await api.get<SalesByCategoryDto[]>('/api/v1/dashboard/sales-by-category', { params })
    return data
  },
}
