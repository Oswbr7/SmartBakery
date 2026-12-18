import { addToCart, calculateTotals, removeFromCart, type CartLine } from '@/features/sales/saleCart'
import type { ProductDto } from '@/types/api'

const cake: ProductDto = {
  id: '01920000-0000-7000-8000-000000000030',
  categoryId: '01920000-0000-7000-8000-000000000020',
  categoryName: 'Pasteles',
  name: 'Pastel de Chocolate',
  description: null,
  price: 350,
  isActive: true,
  stock: 10,
  createdAt: '2026-01-01T00:00:00Z',
  updatedAt: '2026-01-01T00:00:00Z',
}

const cookie: ProductDto = { ...cake, id: '01920000-0000-7000-8000-000000000031', name: 'Galleta', price: 25.5 }

describe('saleCart', () => {
  it('adds a product to an empty cart', () => {
    const cart = addToCart([], cake, 2)

    expect(cart).toHaveLength(1)
    expect(cart[0].quantity).toBe(2)
  })

  it('merges quantities when the product is already in the cart', () => {
    const cart = addToCart(addToCart([], cake, 1), cake, 2)

    expect(cart).toHaveLength(1)
    expect(cart[0].quantity).toBe(3)
  })

  it('removes a product from the cart', () => {
    const cart = removeFromCart([{ product: cake, quantity: 1 }, { product: cookie, quantity: 4 }], cake.id)

    expect(cart).toHaveLength(1)
    expect(cart[0].product.id).toBe(cookie.id)
  })

  it('calculates subtotal, discount and total', () => {
    const cart: CartLine[] = [
      { product: cake, quantity: 2 }, // 700
      { product: cookie, quantity: 4 }, // 102
    ]

    const totals = calculateTotals(cart, 70)

    expect(totals.subtotal).toBe(802)
    expect(totals.discount).toBe(70)
    expect(totals.total).toBe(732)
  })

  it('caps the discount at the subtotal', () => {
    const totals = calculateTotals([{ product: cookie, quantity: 1 }], 9999)

    expect(totals.discount).toBe(25.5)
    expect(totals.total).toBe(0)
  })

  it('empty cart totals zero', () => {
    expect(calculateTotals([], 0)).toEqual({ subtotal: 0, discount: 0, total: 0 })
  })
})
