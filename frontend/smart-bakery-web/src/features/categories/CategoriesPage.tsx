import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Pencil, Plus } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { categoryService } from '@/services/categoryService'
import { useIsAdmin } from '@/stores/authStore'
import { getApiErrorMessage } from '@/lib/api'
import type { CategoryDto } from '@/types/api'

const categorySchema = z.object({
  name: z.string().min(1, 'El nombre es obligatorio.').max(100, 'Máximo 100 caracteres.'),
  description: z.string().optional(),
})

type CategoryFormValues = z.infer<typeof categorySchema>

export function CategoriesPage() {
  const isAdmin = useIsAdmin()
  const queryClient = useQueryClient()
  const [dialogOpen, setDialogOpen] = useState(false)
  const [editing, setEditing] = useState<CategoryDto | null>(null)

  const categoriesQuery = useQuery({
    queryKey: ['categories'],
    queryFn: () => categoryService.getAll(),
  })

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<CategoryFormValues>({ resolver: zodResolver(categorySchema) })

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['categories'] })

  const saveMutation = useMutation({
    mutationFn: (values: CategoryFormValues) =>
      editing
        ? categoryService.update(editing.id, { name: values.name, description: values.description || undefined })
        : categoryService.create({ name: values.name, description: values.description || undefined }),
    onSuccess: () => {
      invalidate()
      closeDialog()
    },
  })

  const statusMutation = useMutation({
    mutationFn: (category: CategoryDto) => categoryService.setStatus(category.id, !category.isActive),
    onSuccess: invalidate,
  })

  const openCreate = () => {
    setEditing(null)
    reset({ name: '', description: '' })
    setDialogOpen(true)
  }

  const openEdit = (category: CategoryDto) => {
    setEditing(category)
    reset({ name: category.name, description: category.description ?? '' })
    setDialogOpen(true)
  }

  const closeDialog = () => {
    setDialogOpen(false)
    setEditing(null)
    saveMutation.reset()
  }

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Categorías</h1>
          <p className="text-sm text-muted-foreground">Catálogo de categorías de productos.</p>
        </div>
        {isAdmin && (
          <Button onClick={openCreate}>
            <Plus className="size-4" />
            Nueva categoría
          </Button>
        )}
      </div>

      <Card>
        <CardContent className="p-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Nombre</TableHead>
                <TableHead>Descripción</TableHead>
                <TableHead>Estado</TableHead>
                {isAdmin && <TableHead className="w-40 text-right">Acciones</TableHead>}
              </TableRow>
            </TableHeader>
            <TableBody>
              {categoriesQuery.isLoading && (
                <TableRow>
                  <TableCell colSpan={4} className="text-center text-muted-foreground">
                    Cargando categorías…
                  </TableCell>
                </TableRow>
              )}

              {categoriesQuery.isError && (
                <TableRow>
                  <TableCell colSpan={4} className="text-center text-destructive">
                    {getApiErrorMessage(categoriesQuery.error, 'No se pudieron cargar las categorías.')}
                  </TableCell>
                </TableRow>
              )}

              {categoriesQuery.data?.length === 0 && (
                <TableRow>
                  <TableCell colSpan={4} className="text-center text-muted-foreground">
                    No hay categorías todavía.
                  </TableCell>
                </TableRow>
              )}

              {categoriesQuery.data?.map((category) => (
                <TableRow key={category.id}>
                  <TableCell className="font-medium">{category.name}</TableCell>
                  <TableCell className="text-muted-foreground">{category.description ?? '—'}</TableCell>
                  <TableCell>
                    <Badge variant={category.isActive ? 'default' : 'secondary'}>
                      {category.isActive ? 'Activa' : 'Inactiva'}
                    </Badge>
                  </TableCell>
                  {isAdmin && (
                    <TableCell className="text-right">
                      <div className="flex justify-end gap-2">
                        <Button variant="outline" size="sm" onClick={() => openEdit(category)}>
                          <Pencil className="size-4" />
                          Editar
                        </Button>
                        <Button
                          variant="ghost"
                          size="sm"
                          disabled={statusMutation.isPending}
                          onClick={() => statusMutation.mutate(category)}
                        >
                          {category.isActive ? 'Desactivar' : 'Activar'}
                        </Button>
                      </div>
                    </TableCell>
                  )}
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>

      <Dialog open={dialogOpen} onOpenChange={(open) => (open ? setDialogOpen(true) : closeDialog())}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{editing ? 'Editar categoría' : 'Nueva categoría'}</DialogTitle>
            <DialogDescription>
              {editing ? `Actualiza los datos de "${editing.name}".` : 'Registra una categoría nueva.'}
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleSubmit((values) => saveMutation.mutate(values))} className="space-y-4" noValidate>
            <div className="space-y-2">
              <Label htmlFor="category-name">Nombre</Label>
              <Input id="category-name" {...register('name')} />
              {errors.name && <p className="text-sm text-destructive">{errors.name.message}</p>}
            </div>

            <div className="space-y-2">
              <Label htmlFor="category-description">Descripción (opcional)</Label>
              <Input id="category-description" {...register('description')} />
            </div>

            {saveMutation.isError && (
              <p className="text-sm text-destructive" role="alert">
                {getApiErrorMessage(saveMutation.error, 'No se pudo guardar la categoría.')}
              </p>
            )}

            <div className="flex justify-end gap-2">
              <Button type="button" variant="outline" onClick={closeDialog}>
                Cancelar
              </Button>
              <Button type="submit" disabled={saveMutation.isPending}>
                {saveMutation.isPending ? 'Guardando…' : 'Guardar'}
              </Button>
            </div>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  )
}
