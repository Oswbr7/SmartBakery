import { api } from '@/lib/api'

export type ModelStatus = 'Candidate' | 'Production' | 'Rejected' | 'Retired'

export interface ModelVersionDto {
  id: string
  version: string
  algorithm: string
  status: ModelStatus
  mae: number | null
  rmse: number | null
  r2: number | null
  trainingDate: string
}

export const modelService = {
  async getAll(): Promise<ModelVersionDto[]> {
    const { data } = await api.get<ModelVersionDto[]>('/api/v1/models')
    return data
  },

  async train(): Promise<ModelVersionDto> {
    const { data } = await api.post<ModelVersionDto>('/api/v1/models/train')
    return data
  },

  async promote(id: string): Promise<ModelVersionDto> {
    const { data } = await api.post<ModelVersionDto>(`/api/v1/models/${id}/promote`)
    return data
  },

  async reject(id: string): Promise<ModelVersionDto> {
    const { data } = await api.post<ModelVersionDto>(`/api/v1/models/${id}/reject`)
    return data
  },
}
