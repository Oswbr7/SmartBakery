import { api } from '@/lib/api'
import type { PagedResult } from '@/types/api'

export interface PredictionDto {
  id: string
  productId: string
  productName: string
  predictionDate: string
  predictedQuantity: number
  modelVersion: string
  createdAt: string
}

export interface GetPredictionsParams {
  page?: number
  pageSize?: number
  productId?: string
  from?: string
  to?: string
}

export interface BatchPredictionsResponse {
  date: string
  predictions: {
    productId: string
    predictedQuantity: number
    modelVersion: string
  }[]
}

export interface ProductForecast {
  productId: string
  productName: string
  totalQuantity: number
  lowTotal: number | null
  highTotal: number | null
  daily: { date: string; quantity: number; low: number | null; high: number | null }[]
}

export interface ForecastResponse {
  startDate: string
  days: number
  algorithm: string
  modelVersion: string
  products: ProductForecast[]
}

export const predictionService = {
  async getPaged(params: GetPredictionsParams): Promise<PagedResult<PredictionDto>> {
    const { data } = await api.get<PagedResult<PredictionDto>>('/api/v1/predictions', { params })
    return data
  },

  async create(productId: string, date: string): Promise<PredictionDto> {
    const { data } = await api.post<PredictionDto>('/api/v1/predictions', { productId, date })
    return data
  },

  async createBatch(date: string, productIds: string[]): Promise<BatchPredictionsResponse> {
    const { data } = await api.post<BatchPredictionsResponse>('/api/v1/predictions/batch', {
      date,
      productIds,
    })
    return data
  },

  async getForecast(days = 7): Promise<ForecastResponse> {
    const { data } = await api.get<ForecastResponse>('/api/v1/predictions/forecast', {
      params: { days },
    })
    return data
  },
}
