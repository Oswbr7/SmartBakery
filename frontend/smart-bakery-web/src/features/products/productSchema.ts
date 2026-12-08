import { z } from 'zod'

// El precio llega como string desde el <input>; se valida aquí y se
// convierte a número al enviar. El backend recalcula todo de todos modos.
export const productSchema = z.object({
  name: z.string().min(1, 'El nombre es obligatorio.').max(150, 'Máximo 150 caracteres.'),
  categoryId: z.string().min(1, 'Selecciona una categoría.'),
  price: z
    .string()
    .min(1, 'El precio es obligatorio.')
    .refine((value) => !Number.isNaN(Number(value)) && Number(value) > 0, {
      message: 'El precio debe ser mayor que cero.',
    }),
  description: z.string().optional(),
})

export type ProductFormValues = z.infer<typeof productSchema>
