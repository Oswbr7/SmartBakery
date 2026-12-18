import axios, { AxiosError } from 'axios'
import { useAuthStore } from '@/stores/authStore'
import type { ApiErrorBody } from '@/types/api'

// El frontend SOLO habla con la API .NET (nunca con PostgreSQL ni Python).
export const api = axios.create({
  baseURL: import.meta.env.VITE_API_URL ?? 'https://localhost:5001',
})

// Adjunta el JWT de la sesión y un ID de correlación a cada request.
api.interceptors.request.use((config) => {
  const token = useAuthStore.getState().token
  if (token) {
    config.headers.Authorization = `Bearer ${token}`
  }
  config.headers['X-Correlation-Id'] = crypto.randomUUID()
  return config
})

// Un 401 significa token ausente/expirado: se cierra la sesión y se vuelve al login.
api.interceptors.response.use(
  (response) => response,
  (error: AxiosError) => {
    if (error.response?.status === 401 && window.location.pathname !== '/login') {
      useAuthStore.getState().logout()
      window.location.assign('/login')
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
