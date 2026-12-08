import { productSchema } from '@/features/products/productSchema'

const validValues = {
  name: 'Pastel de Chocolate',
  categoryId: '01920000-0000-7000-8000-000000000020',
  price: '350.00',
  description: '',
}

describe('productSchema', () => {
  it('accepts valid values', () => {
    expect(productSchema.safeParse(validValues).success).toBe(true)
  })

  it('rejects an empty name', () => {
    const result = productSchema.safeParse({ ...validValues, name: '' })
    expect(result.success).toBe(false)
  })

  it('rejects a missing category', () => {
    const result = productSchema.safeParse({ ...validValues, categoryId: '' })
    expect(result.success).toBe(false)
  })

  it.each(['0', '-10', 'abc', ''])('rejects invalid price "%s"', (price) => {
    const result = productSchema.safeParse({ ...validValues, price })
    expect(result.success).toBe(false)
  })
})
