import { api } from '@/lib/api'
import type { AuthResponse, UserDto } from '@/types/api'

export interface RegisterRequest {
  username: string
  email: string
  password: string
}

export interface LoginRequest {
  email: string
  password: string
}

export const authService = {
  async login(request: LoginRequest): Promise<AuthResponse> {
    const { data } = await api.post<AuthResponse>('/api/v1/auth/login', request)
    return data
  },

  async register(request: RegisterRequest): Promise<UserDto> {
    const { data } = await api.post<UserDto>('/api/v1/auth/register', request)
    return data
  },

  async me(): Promise<UserDto> {
    const { data } = await api.get<UserDto>('/api/v1/auth/me')
    return data
  },
}
