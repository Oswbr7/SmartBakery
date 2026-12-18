import { api } from '@/lib/api'
import type { PagedResult } from '@/types/api'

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

export interface ExperimentDto {
  id: string
  name: string
  datasetVersion: string
  rows: number
  bestAlgorithm: string
  features: string[]
  hyperparameters: Record<string, Record<string, unknown>>
  metrics: Record<string, { val: { mae: number }; test: { mae: number; r2: number } }>
  createdAt: string
}

export interface ModelMonitoringDto {
  comparedPredictions: number
  daysWithSales: number
  mae: number | null
  rmse: number | null
  meanError: number | null
  withinOneUnitPercent: number | null
}

export interface CurrentModelInfo {
  version: string
  algorithm: string
  trainedAt: string
  trainEndDate: string
  bestBy: string
  featureImportance: Record<string, number> | null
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

  async getExperiments(): Promise<PagedResult<ExperimentDto>> {
    const { data } = await api.get<PagedResult<ExperimentDto>>('/api/v1/models/experiments')
    return data
  },

  async getMonitoring(): Promise<ModelMonitoringDto> {
    const { data } = await api.get<ModelMonitoringDto>('/api/v1/models/monitoring')
    return data
  },

  async getCurrent(): Promise<CurrentModelInfo> {
    const { data } = await api.get<CurrentModelInfo>('/api/v1/models/current')
    return data
  },
}
