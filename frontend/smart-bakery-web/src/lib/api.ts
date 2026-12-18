import axios, { AxiosError } from 'axios'
import { useAuthStore } from '@/stores/authStore'
import type { ApiErrorBody, AuthResponse } from '@/types/api'

// El frontend SOLO habla con la API .NET (nunca con PostgreSQL ni Python).
export const api = axios.create({
  baseURL: import.meta.env.VITE_API_URL ?? 'https://localhost:5001',
})

api.interceptors.request.use((config) => {
  const token = useAuthStore.getState().token
  if (token) {
    config.headers.Authorization = `Bearer ${token}`
  }
  config.headers['X-Correlation-Id'] = crypto.randomUUID()
  return config
})

// Promesa única para que varias respuestas 401 simultáneas compartan UN solo refresh.
let refreshPromise: Promise<AuthResponse> | null = null

async function tryRefreshSession(): Promise<AuthResponse | null> {
  const refreshToken = useAuthStore.getState().refreshToken
  if (!refreshToken) return null

  refreshPromise ??= axios
    .post<AuthResponse>(`${api.defaults.baseURL}/api/v1/auth/refresh`, { refreshToken })
    .then((response) => {
      const data = response.data
      useAuthStore.getState().setTokens(data.accessToken, data.refreshToken)
      return data
    })
    .finally(() => {
      refreshPromise = null
    })

  try {
    return await refreshPromise
  } catch {
    return null
  }
}

api.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const originalRequest = error.config as (typeof error.config & { _retry?: boolean }) | undefined
    const url = originalRequest?.url ?? ''
    const isAuthEndpoint = url.includes('/auth/login') || url.includes('/auth/refresh')

    if (error.response?.status === 401 && originalRequest && !isAuthEndpoint && !originalRequest._retry) {
      originalRequest._retry = true
      const refreshed = await tryRefreshSession()

      if (refreshed) {
        originalRequest.headers.Authorization = `Bearer ${refreshed.accessToken}`
        return api(originalRequest)
      }

      useAuthStore.getState().logout()
      if (window.location.pathname !== '/login') {
        window.location.assign('/login')
      }
    }

    return Promise.reject(error)
  },
)

/** Extrae el mensaje del formato de error estándar de la API. */
export function getApiErrorMessage(error: unknown, fallback = 'Ocurrió un error inesperado.'): string {
  if (axios.isAxiosError<ApiErrorBody>(error)) {
    return error.response?.data?.message ?? fallback
  }
  return fallback
}
