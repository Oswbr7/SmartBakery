import { Navigate, Outlet } from 'react-router'
import { useAuthStore } from '@/stores/authStore'

/** Redirige al login si no hay sesión. Envuelve todas las rutas privadas. */
export function ProtectedRoute() {
  const token = useAuthStore((state) => state.token)

  if (!token) {
    return <Navigate to="/login" replace />
  }

  return <Outlet />
}
