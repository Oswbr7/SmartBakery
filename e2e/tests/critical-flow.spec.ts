import { test, expect } from '@playwright/test'

// Credenciales del usuario Admin creado por el job de CI (o localmente).
const email = process.env.E2E_ADMIN_EMAIL ?? 'admin-e2e@smartbakery.local'
const password = process.env.E2E_ADMIN_PASSWORD ?? 'Password123!'
const suffix = Date.now().toString().slice(-6)

async function selectByOptionText(page: import('@playwright/test').Page, selectId: string, text: string) {
  const value = await page
    .locator(`${selectId} option`, { hasText: text })
    .first()
    .getAttribute('value')
  if (!value) throw new Error(`Option containing "${text}" not found in ${selectId}`)
  await page.locator(selectId).selectOption(value)
}

test('flujo crítico: login → categoría → producto → venta → predicción', async ({ page }) => {
  // 1. Login como Admin
  await page.goto('/login')
  await page.getByLabel(/email/i).fill(email)
  await page.getByLabel(/contraseña/i).fill(password)
  await page.getByRole('button', { name: /iniciar sesión/i }).click()
  await expect(page).toHaveURL(/\/dashboard/)

  // 2. Crear categoría
  await page.getByRole('link', { name: 'Categorías' }).click()
  await page.getByRole('button', { name: /nueva categoría/i }).click()
  await page.getByLabel(/nombre/i).fill(`E2E Pasteles ${suffix}`)
  await page.getByRole('button', { name: 'Guardar' }).click()
  await expect(page.getByText(`E2E Pasteles ${suffix}`)).toBeVisible()

  // 3. Crear producto
  await page.getByRole('link', { name: 'Productos' }).click()
  await page.getByRole('button', { name: /nuevo producto/i }).click()
  await page.getByLabel(/nombre/i).fill(`Pastel E2E ${suffix}`)
  await page.locator('#product-category').selectOption({ label: `E2E Pasteles ${suffix}` })
  await page.getByLabel(/precio/i).fill('350')
  await page.getByRole('button', { name: 'Guardar' }).click()
  await expect(page.getByText(`Pastel E2E ${suffix}`)).toBeVisible()

  // 4. Registrar venta (2 unidades)
  await page.getByRole('link', { name: 'Ventas' }).click()
  await page.getByRole('button', { name: /nueva venta/i }).click()
  await selectByOptionText(page, '#sale-product', `Pastel E2E ${suffix}`)
  await page.getByLabel(/cantidad/i).fill('2')
  await page.getByRole('button', { name: 'Agregar' }).click()
  await page.getByRole('button', { name: /registrar venta/i }).click()
  await expect(page.getByRole('button', { name: /nueva venta/i })).toBeVisible()

  // 5. Generar predicción (sobre un producto con >=30 días de historial)
  await page.getByRole('link', { name: 'Predicciones' }).click()
  await selectByOptionText(page, '#pred-product', 'Pastel de Chocolate')
  await page.getByRole('button', { name: 'Predecir' }).click()
  await expect(page.getByText(/\d+\.\d+\s*uds\./)).toBeVisible()
})
