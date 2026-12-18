import { api } from '@/lib/api'

export interface UserManagementDto {
  id: string
  username: string
  email: string
  role: 'Admin' | 'Employee'
  isActive: boolean
  createdAt: string
}

export const userService = {
  async getAll(): Promise<UserManagementDto[]> {
    const { data } = await api.get<UserManagementDto[]>('/api/v1/users')
    return data
  },

  async changeRole(id: string, role: 'Admin' | 'Employee'): Promise<UserManagementDto> {
    const { data } = await api.patch<UserManagementDto>(`/api/v1/users/${id}/role`, { role })
    return data
  },

  async setStatus(id: string, isActive: boolean): Promise<UserManagementDto> {
    const { data } = await api.patch<UserManagementDto>(`/api/v1/users/${id}/status`, { isActive })
    return data
  },
}
