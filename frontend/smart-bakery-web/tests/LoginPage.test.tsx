import { render, screen, fireEvent, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter, Route, Routes } from 'react-router'
import { vi, type Mock } from 'vitest'
import { LoginPage } from '@/features/auth/LoginPage'
import { authService } from '@/services/authService'
import { useAuthStore } from '@/stores/authStore'

vi.mock('@/services/authService', () => ({
  authService: { login: vi.fn(), register: vi.fn(), me: vi.fn() },
}))

function renderLogin() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={['/login']}>
        <Routes>
          <Route path="/login" element={<LoginPage />} />
          <Route path="/dashboard" element={<div>Página de productos</div>} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('LoginPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    useAuthStore.getState().logout()
  })

  it('shows validation errors on empty submit without calling the API', async () => {
    renderLogin()

    fireEvent.click(screen.getByRole('button', { name: /iniciar sesión/i }))

    expect(await screen.findByText('El email es obligatorio.')).toBeInTheDocument()
    expect(screen.getByText('La contraseña es obligatoria.')).toBeInTheDocument()
    expect(authService.login).not.toHaveBeenCalled()
  })

  it('rejects an invalid email format', async () => {
    renderLogin()

    fireEvent.change(screen.getByLabelText(/email/i), { target: { value: 'no-es-email' } })
    fireEvent.change(screen.getByLabelText(/contraseña/i), { target: { value: 'Password123!' } })
    fireEvent.click(screen.getByRole('button', { name: /iniciar sesión/i }))

    expect(await screen.findByText('Ingresa un email válido.')).toBeInTheDocument()
    expect(authService.login).not.toHaveBeenCalled()
  })

  it('stores the session and navigates to products on success', async () => {
    ;(authService.login as Mock).mockResolvedValue({
      accessToken: 'jwt-token', refreshToken: 'refresh-token',
      expiresAt: '2026-12-12T00:00:00Z',
      user: { id: 'u1', username: 'ana', email: 'ana@smartbakery.local', role: 'Employee' },
    })
    renderLogin()

    fireEvent.change(screen.getByLabelText(/email/i), { target: { value: 'ana@smartbakery.local' } })
    fireEvent.change(screen.getByLabelText(/contraseña/i), { target: { value: 'Password123!' } })
    fireEvent.click(screen.getByRole('button', { name: /iniciar sesión/i }))

    expect(await screen.findByText('Página de productos')).toBeInTheDocument()
    expect(useAuthStore.getState().token).toBe('jwt-token')
    expect(useAuthStore.getState().user?.username).toBe('ana')
  })

  it('shows the backend error message on invalid credentials', async () => {
    ;(authService.login as Mock).mockRejectedValue({
      isAxiosError: true,
      response: { status: 401, data: { message: 'Invalid email or password.' } },
    })
    renderLogin()

    fireEvent.change(screen.getByLabelText(/email/i), { target: { value: 'ana@smartbakery.local' } })
    fireEvent.change(screen.getByLabelText(/contraseña/i), { target: { value: 'WrongPass1' } })
    fireEvent.click(screen.getByRole('button', { name: /iniciar sesión/i }))

    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('Invalid email or password.'))
  })
})
