import { render, screen, fireEvent } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { vi, type Mock } from 'vitest'
import { ProductsPage } from '@/features/products/ProductsPage'
import { categoryService } from '@/services/categoryService'
import { productService } from '@/services/productService'
import { useAuthStore } from '@/stores/authStore'

vi.mock('@/services/productService', () => ({
  productService: { getPaged: vi.fn(), getById: vi.fn(), create: vi.fn(), update: vi.fn(), setStatus: vi.fn() },
}))
vi.mock('@/services/categoryService', () => ({
  categoryService: { getAll: vi.fn(), create: vi.fn(), update: vi.fn(), setStatus: vi.fn() },
}))

const products = [
  {
    id: 'p1',
    categoryId: 'c1',
    categoryName: 'Pasteles',
    name: 'Pastel de Chocolate',
    description: 'Pastel de chocolate amargo',
    price: 350,
    isActive: true,
    stock: 10,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
  },
  {
    id: 'p2',
    categoryId: 'c2',
    categoryName: 'Galletas',
    name: 'Galleta de Chispas',
    description: null,
    price: 25,
    isActive: false,
    stock: 0,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
  },
]

function renderProducts() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={queryClient}>
      <ProductsPage />
    </QueryClientProvider>,
  )
}

describe('ProductsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    ;(categoryService.getAll as Mock).mockResolvedValue([
      { id: 'c1', name: 'Pasteles', description: null, isActive: true },
    ])
    ;(productService.getPaged as Mock).mockResolvedValue({
      items: products,
      page: 1,
      pageSize: 10,
      totalItems: 2,
      totalPages: 1,
    })
  })

  it('renders products with formatted price and status', async () => {
    useAuthStore.getState().setAuth('token', 'refresh-token', { id: 'u1', username: 'emp', email: 'e@x.com', role: 'Employee' })
    renderProducts()

    expect(await screen.findByText('Pastel de Chocolate')).toBeInTheDocument()
    expect(screen.getByText('Galleta de Chispas')).toBeInTheDocument()
    expect(screen.getByText(/350/)).toBeInTheDocument()
    expect(screen.getByText('Inactivo')).toBeInTheDocument()
  })

  it('hides management actions for Employee and shows them for Admin', async () => {
    useAuthStore.getState().setAuth('token', 'refresh-token', { id: 'u1', username: 'emp', email: 'e@x.com', role: 'Employee' })
    const { rerender } = renderProducts()
    expect(await screen.findByText('Pastel de Chocolate')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /nuevo producto/i })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /editar/i })).not.toBeInTheDocument()

    useAuthStore.getState().setAuth('token', 'refresh-token', { id: 'u2', username: 'admin', email: 'a@x.com', role: 'Admin' })
    rerender(
      <QueryClientProvider client={new QueryClient()}>
        <ProductsPage />
      </QueryClientProvider>,
    )
    expect(await screen.findByRole('button', { name: /nuevo producto/i })).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: /editar/i }).length).toBeGreaterThan(0)
  })

  it('sends search filter to the backend', async () => {
    useAuthStore.getState().setAuth('token', 'refresh-token', { id: 'u1', username: 'emp', email: 'e@x.com', role: 'Employee' })
    renderProducts()
    await screen.findByText('Pastel de Chocolate')

    fireEvent.change(screen.getByPlaceholderText('Buscar por nombre…'), { target: { value: 'chocolate' } })

    expect(productService.getPaged).toHaveBeenLastCalledWith(
      expect.objectContaining({ page: 1, search: 'chocolate' }),
    )
  })

  it('shows an error message when the API fails', async () => {
    useAuthStore.getState().setAuth('token', 'refresh-token', { id: 'u1', username: 'emp', email: 'e@x.com', role: 'Employee' })
    ;(productService.getPaged as Mock).mockRejectedValue({
      isAxiosError: true,
      response: { status: 500, data: { message: 'Database unavailable' } },
    })
    renderProducts()

    expect(await screen.findByText('Database unavailable')).toBeInTheDocument()
  })
})
