import { api } from '@/lib/api'
import type { PagedResult, SaleDto, SaleSummaryDto } from '@/types/api'

export interface GetSalesParams {
  page?: number
  pageSize?: number
  /** Fechas en formato ISO UTC (el backend las exige en UTC). */
  from?: string
  to?: string
}

export interface CreateSaleItemRequest {
  productId: string
  quantity: number
}

export interface CreateSaleRequest {
  saleDate: string
  items: CreateSaleItemRequest[]
  discountAmount?: number
  promotionId?: string
}

export const saleService = {
  async getPaged(params: GetSalesParams): Promise<PagedResult<SaleSummaryDto>> {
    const { data } = await api.get<PagedResult<SaleSummaryDto>>('/api/v1/sales', { params })
    return data
  },

  async getById(id: string): Promise<SaleDto> {
    const { data } = await api.get<SaleDto>(`/api/v1/sales/${id}`)
    return data
  },

  async create(request: CreateSaleRequest): Promise<SaleDto> {
    const { data } = await api.post<SaleDto>('/api/v1/sales', request)
    return data
  },
}
