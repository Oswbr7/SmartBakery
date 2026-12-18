import { render, screen, fireEvent, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { vi, type Mock } from 'vitest'
import { PromotionsPage } from '@/features/promotions/PromotionsPage'
import { promotionService } from '@/services/promotionService'
import { useAuthStore } from '@/stores/authStore'

vi.mock('@/services/promotionService', () => ({
  promotionService: { getAll: vi.fn(), create: vi.fn(), update: vi.fn(), setStatus: vi.fn() },
}))

function renderPromotions() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={queryClient}>
      <PromotionsPage />
    </QueryClientProvider>,
  )
}

describe('PromotionsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    ;(promotionService.getAll as Mock).mockResolvedValue([
      {
        id: 'p1',
        name: 'Temporada Navideña',
        description: null,
        discountPercentage: 15,
        startDate: '2026-12-10',
        endDate: '2026-12-25',
        isActive: true,
      },
    ])
  })

  it('creates a promotion with valid dates as Admin', async () => {
    useAuthStore.getState().setAuth('token', 'refresh-token', { id: 'a1', username: 'admin', email: 'a@x.com', role: 'Admin' })
    ;(promotionService.create as Mock).mockResolvedValue({ id: 'p2' })
    renderPromotions()

    expect(await screen.findByText('Temporada Navideña')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: /nueva promoción/i }))

    fireEvent.change(screen.getByLabelText(/nombre/i), { target: { value: 'Verano Dulce' } })
    fireEvent.change(screen.getByLabelText(/descuento \(%\)/i), { target: { value: '10' } })
    fireEvent.change(screen.getByLabelText(/desde/i), { target: { value: '2026-07-01' } })
    fireEvent.change(screen.getByLabelText(/hasta/i), { target: { value: '2026-07-21' } })
    fireEvent.click(screen.getByRole('button', { name: 'Guardar' }))

    await waitFor(() =>
      expect(promotionService.create).toHaveBeenCalledWith(
        expect.objectContaining({ name: 'Verano Dulce', discountPercentage: 10, startDate: '2026-07-01', endDate: '2026-07-21' }),
      ),
    )
  })

  it('deactivates a promotion as Admin', async () => {
    useAuthStore.getState().setAuth('token', 'refresh-token', { id: 'a1', username: 'admin', email: 'a@x.com', role: 'Admin' })
    renderPromotions()
    await screen.findByText('Temporada Navideña')

    fireEvent.click(screen.getByRole('button', { name: /desactivar/i }))
    await waitFor(() => expect(promotionService.setStatus).toHaveBeenCalledWith('p1', false))
  })

  it('hides management actions for Employee', async () => {
    useAuthStore.getState().setAuth('token', 'refresh-token', { id: 'e1', username: 'emp', email: 'e@x.com', role: 'Employee' })
    renderPromotions()
    expect(await screen.findByText('Temporada Navideña')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /nueva promoción/i })).not.toBeInTheDocument()
  })
})
