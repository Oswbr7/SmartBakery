import type { ProductDto } from '@/types/api'

/** Renglón del carrito de venta (solo existe en el cliente, antes de enviar). */
export interface CartLine {
  product: ProductDto
  quantity: number
}

/**
 * Agrega un producto al carrito. Si ya existe, suma la cantidad.
 * La misma regla que el backend: un producto no puede aparecer dos veces.
 */
export function addToCart(cart: CartLine[], product: ProductDto, quantity: number): CartLine[] {
  const existing = cart.find((line) => line.product.id === product.id)

  if (existing) {
    return cart.map((line) =>
      line.product.id === product.id ? { ...line, quantity: line.quantity + quantity } : line,
    )
  }

  return [...cart, { product, quantity }]
}

export function removeFromCart(cart: CartLine[], productId: string): CartLine[] {
  return cart.filter((line) => line.product.id !== productId)
}

/**
 * Totales de VISTA PREVIA. El backend recalcula todo al registrar la venta
 * (el frontend nunca es la fuente de verdad para cálculos monetarios).
 */
export function calculateTotals(cart: CartLine[], discountAmount: number) {
  const subtotal = round2(cart.reduce((sum, line) => sum + line.product.price * line.quantity, 0))
  const discount = round2(Math.max(0, Math.min(discountAmount, subtotal)))

  return {
    subtotal,
    discount,
    total: round2(subtotal - discount),
  }
}

function round2(value: number): number {
  return Math.round(value * 100) / 100
}
