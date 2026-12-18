import { api } from '@/lib/api'

export interface PromotionDto {
  id: string
  name: string
  description: string | null
  discountPercentage: number
  startDate: string
  endDate: string
  isActive: boolean
}

export interface PromotionRequest {
  name: string
  description?: string
  discountPercentage: number
  startDate: string
  endDate: string
}

export const promotionService = {
  async getAll(isActive?: boolean): Promise<PromotionDto[]> {
    const { data } = await api.get<PromotionDto[]>('/api/v1/promotions', {
      params: isActive === undefined ? {} : { isActive },
    })
    return data
  },

  async create(request: PromotionRequest): Promise<PromotionDto> {
    const { data } = await api.post<PromotionDto>('/api/v1/promotions', request)
    return data
  },

  async update(id: string, request: PromotionRequest): Promise<PromotionDto> {
    const { data } = await api.put<PromotionDto>(`/api/v1/promotions/${id}`, { id, ...request })
    return data
  },

  async setStatus(id: string, isActive: boolean): Promise<PromotionDto> {
    const { data } = await api.patch<PromotionDto>(`/api/v1/promotions/${id}/status`, { isActive })
    return data
  },
}
