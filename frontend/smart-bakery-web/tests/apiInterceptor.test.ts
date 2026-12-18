import axios, { type InternalAxiosRequestConfig } from 'axios'
import { api } from '@/lib/api'
import { useAuthStore } from '@/stores/authStore'

describe('api interceptor (refresh token)', () => {
  const originalAdapter = api.defaults.adapter

  afterEach(() => {
    api.defaults.adapter = originalAdapter
    vi.restoreAllMocks()
    useAuthStore.getState().logout()
  })

  it('on 401 refreshes the session once and retries the original request', async () => {
    useAuthStore.getState().setAuth('expired-token', 'valid-refresh', {
      id: 'u1', username: 'ana', email: 'ana@smartbakery.local', role: 'Employee',
    })

    const postSpy = vi.spyOn(axios, 'post').mockResolvedValue({
      data: { accessToken: 'new-token', refreshToken: 'new-refresh', expiresAt: '2026-12-20T00:00:00Z', user: {} },
    })

    let calls = 0
    api.defaults.adapter = vi.fn(async (config: InternalAxiosRequestConfig) => {
      calls++
      if (calls === 1) {
        const error = new Error('Request failed with status code 401') as Error & { response?: unknown; config?: unknown }
        error.response = { status: 401, data: {}, headers: {}, config }
        error.config = config
        throw error
      }
      return { status: 200, statusText: 'OK', headers: {}, config, data: { ok: true } }
    })

    const result = await api.get('/api/v1/products')

    expect(result.data).toEqual({ ok: true })
    expect(calls).toBe(2)
    expect(postSpy).toHaveBeenCalledWith(
      expect.stringContaining('/api/v1/auth/refresh'),
      { refreshToken: 'valid-refresh' },
    )
    expect(useAuthStore.getState().token).toBe('new-token')
  })
})
