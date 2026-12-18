import { api } from '@/lib/api'
import type { PagedResult, ProductDto } from '@/types/api'

export interface GetProductsParams {
  page?: number
  pageSize?: number
  categoryId?: string
  isActive?: boolean
  search?: string
}

export interface ProductRequest {
  categoryId: string
  name: string
  description?: string
  price: number
}

export const productService = {
  async getPaged(params: GetProductsParams): Promise<PagedResult<ProductDto>> {
    const { data } = await api.get<PagedResult<ProductDto>>('/api/v1/products', { params })
    return data
  },

  async getById(id: string): Promise<ProductDto> {
    const { data } = await api.get<ProductDto>(`/api/v1/products/${id}`)
    return data
  },

  async create(request: ProductRequest): Promise<ProductDto> {
    const { data } = await api.post<ProductDto>('/api/v1/products', request)
    return data
  },

  async update(id: string, request: ProductRequest): Promise<ProductDto> {
    const { data } = await api.put<ProductDto>(`/api/v1/products/${id}`, request)
    return data
  },

  async setStatus(id: string, isActive: boolean): Promise<ProductDto> {
    const { data } = await api.patch<ProductDto>(`/api/v1/products/${id}/status`, { isActive })
    return data
  },

  async getPriceHistory(id: string): Promise<{ id: string; oldPrice: number; newPrice: number; changedAt: string }[]> {
    const { data } = await api.get(`/api/v1/products/${id}/price-history`)
    return data
  },

  async receiveStock(id: string, quantity: number): Promise<ProductDto> {
    const { data } = await api.post<ProductDto>(`/api/v1/products/${id}/stock`, { quantity })
    return data
  },
}
