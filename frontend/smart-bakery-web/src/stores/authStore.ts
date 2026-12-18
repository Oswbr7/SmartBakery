import { create } from 'zustand'
import { persist } from 'zustand/middleware'
import type { UserDto } from '@/types/api'

interface AuthState {
  token: string | null
  refreshToken: string | null
  user: UserDto | null
  setAuth: (token: string, refreshToken: string, user: UserDto) => void
  setTokens: (token: string, refreshToken: string) => void
  logout: () => void
}

// persist guarda el estado en localStorage: la sesión sobrevive al refresh.
export const useAuthStore = create<AuthState>()(
  persist(
    (set) => ({
      token: null,
      refreshToken: null,
      user: null,
      setAuth: (token, refreshToken, user) => set({ token, refreshToken, user }),
      setTokens: (token, refreshToken) => set({ token, refreshToken }),
      logout: () => set({ token: null, refreshToken: null, user: null }),
    }),
    { name: 'smart-bakery-auth' },
  ),
)

export const useIsAdmin = () => useAuthStore((state) => state.user?.role === 'Admin')
