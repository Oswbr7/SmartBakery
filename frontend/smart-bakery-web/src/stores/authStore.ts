import { create } from 'zustand'
import { persist } from 'zustand/middleware'
import type { UserDto } from '@/types/api'

interface AuthState {
  token: string | null
  user: UserDto | null
  setAuth: (token: string, user: UserDto) => void
  logout: () => void
}

// persist guarda el estado en localStorage: la sesión sobrevive al refresh.
export const useAuthStore = create<AuthState>()(
  persist(
    (set) => ({
      token: null,
      user: null,
      setAuth: (token, user) => set({ token, user }),
      logout: () => set({ token: null, user: null }),
    }),
    { name: 'smart-bakery-auth' },
  ),
)

export const useIsAdmin = () => useAuthStore((state) => state.user?.role === 'Admin')
