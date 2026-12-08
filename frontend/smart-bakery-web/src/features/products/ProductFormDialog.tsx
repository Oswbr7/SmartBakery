import { useEffect } from 'react'
import { useForm, Controller } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { categoryService } from '@/services/categoryService'
import { productService } from '@/services/productService'
import { getApiErrorMessage } from '@/lib/api'
import type { ProductDto } from '@/types/api'
import { productSchema, type ProductFormValues } from './productSchema'

interface ProductFormDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  /** Producto a editar; null = crear uno nuevo. */
  product: ProductDto | null
}

export function ProductFormDialog({ open, onOpenChange, product }: ProductFormDialogProps) {
  const queryClient = useQueryClient()

  const categoriesQuery = useQuery({
    queryKey: ['categories', 'active'],
    queryFn: () => categoryService.getAll(true),
    enabled: open,
  })

  const {
    register,
    handleSubmit,
    control,
    reset,
    formState: { errors },
  } = useForm<ProductFormValues>({ resolver: zodResolver(productSchema) })

  // Al abrir el diálogo se cargan los datos del producto (edición) o se limpia (creación).
  useEffect(() => {
    if (open) {
      reset(
        product
          ? {
              name: product.name,
              categoryId: product.categoryId,
              price: String(product.price),
              description: product.description ?? '',
            }
          : { name: '', categoryId: '', price: '', description: '' },
      )
    }
  }, [open, product, reset])

  const saveMutation = useMutation({
    mutationFn: (values: ProductFormValues) => {
      const request = {
        name: values.name,
        categoryId: values.categoryId,
        price: Number(values.price),
        description: values.description || undefined,
      }
      return product ? productService.update(product.id, request) : productService.create(request)
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['products'] })
      onOpenChange(false)
    },
  })

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{product ? 'Editar producto' : 'Nuevo producto'}</DialogTitle>
          <DialogDescription>
            {product ? `Actualiza los datos de "${product.name}".` : 'Registra un producto nuevo.'}
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit((values) => saveMutation.mutate(values))} className="space-y-4" noValidate>
          <div className="space-y-2">
            <Label htmlFor="product-name">Nombre</Label>
            <Input id="product-name" {...register('name')} />
            {errors.name && <p className="text-sm text-destructive">{errors.name.message}</p>}
          </div>

          <div className="space-y-2">
            <Label htmlFor="product-category">Categoría</Label>
            <Controller
              name="categoryId"
              control={control}
              render={({ field }) => (
                <Select value={field.value} onValueChange={field.onChange}>
                  <SelectTrigger id="product-category">
                    <SelectValue placeholder="Selecciona una categoría" />
                  </SelectTrigger>
                  <SelectContent>
                    {categoriesQuery.data?.map((category) => (
                      <SelectItem key={category.id} value={category.id}>
                        {category.name}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              )}
            />
            {errors.categoryId && <p className="text-sm text-destructive">{errors.categoryId.message}</p>}
          </div>

          <div className="space-y-2">
            <Label htmlFor="product-price">Precio</Label>
            <Input id="product-price" type="number" step="0.01" min="0" {...register('price')} />
            {errors.price && <p className="text-sm text-destructive">{errors.price.message}</p>}
          </div>

          <div className="space-y-2">
            <Label htmlFor="product-description">Descripción (opcional)</Label>
            <Input id="product-description" {...register('description')} />
          </div>

          {saveMutation.isError && (
            <p className="text-sm text-destructive" role="alert">
              {getApiErrorMessage(saveMutation.error, 'No se pudo guardar el producto.')}
            </p>
          )}

          <div className="flex justify-end gap-2">
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
              Cancelar
            </Button>
            <Button type="submit" disabled={saveMutation.isPending}>
              {saveMutation.isPending ? 'Guardando…' : 'Guardar'}
            </Button>
          </div>
        </form>
      </DialogContent>
    </Dialog>
  )
}
