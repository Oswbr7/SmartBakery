import { api } from '@/lib/api'
import type { CategoryDto } from '@/types/api'

export interface CategoryRequest {
  name: string
  description?: string
}

export const categoryService = {
  async getAll(isActive?: boolean): Promise<CategoryDto[]> {
    const { data } = await api.get<CategoryDto[]>('/api/v1/categories', {
      params: isActive === undefined ? {} : { isActive },
    })
    return data
  },

  async create(request: CategoryRequest): Promise<CategoryDto> {
    const { data } = await api.post<CategoryDto>('/api/v1/categories', request)
    return data
  },

  async update(id: string, request: CategoryRequest): Promise<CategoryDto> {
    const { data } = await api.put<CategoryDto>(`/api/v1/categories/${id}`, request)
    return data
  },

  async setStatus(id: string, isActive: boolean): Promise<CategoryDto> {
    const { data } = await api.patch<CategoryDto>(`/api/v1/categories/${id}/status`, { isActive })
    return data
  },
}
