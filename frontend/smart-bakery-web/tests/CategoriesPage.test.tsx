import { render, screen, fireEvent, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { vi, type Mock } from 'vitest'
import { CategoriesPage } from '@/features/categories/CategoriesPage'
import { categoryService } from '@/services/categoryService'
import { useAuthStore } from '@/stores/authStore'

vi.mock('@/services/categoryService', () => ({
  categoryService: { getAll: vi.fn(), create: vi.fn(), update: vi.fn(), setStatus: vi.fn() },
}))

function renderCategories() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={queryClient}>
      <CategoriesPage />
    </QueryClientProvider>,
  )
}

describe('CategoriesPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    ;(categoryService.getAll as Mock).mockResolvedValue([
      { id: 'c1', name: 'Pasteles', description: 'Pasteles completos', isActive: true },
    ])
  })

  it('creates a category as Admin and refreshes the list', async () => {
    useAuthStore.getState().setAuth('token', 'refresh-token', { id: 'a1', username: 'admin', email: 'a@x.com', role: 'Admin' })
    ;(categoryService.create as Mock).mockResolvedValue({ id: 'c2', name: 'Panes', description: null, isActive: true })
    renderCategories()

    expect(await screen.findByText('Pasteles')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: /nueva categoría/i }))

    fireEvent.click(screen.getByRole('button', { name: 'Guardar' }))
    expect(await screen.findByText('El nombre es obligatorio.')).toBeInTheDocument()
    expect(categoryService.create).not.toHaveBeenCalled()

    fireEvent.change(screen.getByLabelText(/nombre/i), { target: { value: 'Panes' } })
    fireEvent.click(screen.getByRole('button', { name: 'Guardar' }))

    await waitFor(() => expect(categoryService.create).toHaveBeenCalledWith({ name: 'Panes', description: undefined }))
  })

  it('deactivates a category from the table', async () => {
    useAuthStore.getState().setAuth('token', 'refresh-token', { id: 'a1', username: 'admin', email: 'a@x.com', role: 'Admin' })
    renderCategories()
    await screen.findByText('Pasteles')

    fireEvent.click(screen.getByRole('button', { name: /desactivar/i }))
    await waitFor(() => expect(categoryService.setStatus).toHaveBeenCalledWith('c1', false))
  })

  it('shows read-only catalog to Employee', async () => {
    useAuthStore.getState().setAuth('token', 'refresh-token', { id: 'e1', username: 'emp', email: 'e@x.com', role: 'Employee' })
    renderCategories()
    expect(await screen.findByText('Pasteles')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /nueva categoría/i })).not.toBeInTheDocument()
  })
})
