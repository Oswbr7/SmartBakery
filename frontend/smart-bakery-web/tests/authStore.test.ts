import { useAuthStore } from '@/stores/authStore'
import type { UserDto } from '@/types/api'

const user: UserDto = {
  id: '01920000-0000-7000-8000-000000000010',
  username: 'ana',
  email: 'ana@smartbakery.local',
  role: 'Admin',
}

describe('authStore', () => {
  beforeEach(() => {
    useAuthStore.getState().logout()
  })

  it('starts without a session', () => {
    expect(useAuthStore.getState().token).toBeNull()
    expect(useAuthStore.getState().user).toBeNull()
  })

  it('setAuth stores the token and the user', () => {
    useAuthStore.getState().setAuth('jwt-token', 'refresh-token', user)

    expect(useAuthStore.getState().token).toBe('jwt-token')
    expect(useAuthStore.getState().user?.username).toBe('ana')
  })

  it('logout clears the session', () => {
    useAuthStore.getState().setAuth('jwt-token', 'refresh-token', user)
    useAuthStore.getState().logout()

    expect(useAuthStore.getState().token).toBeNull()
    expect(useAuthStore.getState().user).toBeNull()
  })
})
