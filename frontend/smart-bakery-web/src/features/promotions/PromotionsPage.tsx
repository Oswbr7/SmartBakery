import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Pencil, Plus } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { promotionService } from '@/services/promotionService'
import { useIsAdmin } from '@/stores/authStore'
import { getApiErrorMessage } from '@/lib/api'
import type { PromotionDto } from '@/services/promotionService'

const promoSchema = z.object({
  name: z.string().min(1, 'El nombre es obligatorio.').max(150),
  discountPercentage: z.string().min(1, 'El % es obligatorio.').refine((v) => Number(v) > 0 && Number(v) <= 100, 'Debe ser entre 1 y 100.'),
  startDate: z.string().min(1, 'Fecha de inicio obligatoria.'),
  endDate: z.string().min(1, 'Fecha de fin obligatoria.'),
  description: z.string().optional(),
}).refine((v) => v.endDate >= v.startDate, { message: 'La fecha fin no puede ser anterior al inicio.', path: ['endDate'] })

type PromoFormValues = z.infer<typeof promoSchema>

export function PromotionsPage() {
  const isAdmin = useIsAdmin()
  const queryClient = useQueryClient()
  const [dialogOpen, setDialogOpen] = useState(false)
  const [editing, setEditing] = useState<PromotionDto | null>(null)

  const promotionsQuery = useQuery({ queryKey: ['promotions'], queryFn: () => promotionService.getAll() })
  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<PromoFormValues>({ resolver: zodResolver(promoSchema) })

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['promotions'] })

  const saveMutation = useMutation({
    mutationFn: (values: PromoFormValues) => {
      const request = {
        name: values.name,
        description: values.description || undefined,
        discountPercentage: Number(values.discountPercentage),
        startDate: values.startDate,
        endDate: values.endDate,
      }
      return editing ? promotionService.update(editing.id, request) : promotionService.create(request)
    },
    onSuccess: () => {
      invalidate()
      closeDialog()
    },
  })

  const statusMutation = useMutation({
    mutationFn: (p: PromotionDto) => promotionService.setStatus(p.id, !p.isActive),
    onSuccess: invalidate,
  })

  const openCreate = () => {
    setEditing(null)
    reset({ name: '', discountPercentage: '10', startDate: '', endDate: '', description: '' })
    setDialogOpen(true)
  }

  const openEdit = (p: PromotionDto) => {
    setEditing(p)
    reset({ name: p.name, discountPercentage: String(p.discountPercentage), startDate: p.startDate, endDate: p.endDate, description: p.description ?? '' })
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
          <h1 className="text-2xl font-semibold">Promociones</h1>
          <p className="text-sm text-muted-foreground">
            Al registrar una venta sin descuento manual, se aplica automáticamente la mejor promoción vigente.
          </p>
        </div>
        {isAdmin && (
          <Button onClick={openCreate}>
            <Plus className="size-4" />
            Nueva promoción
          </Button>
        )}
      </div>

      <Card>
        <CardHeader>
          <CardTitle>Promociones por temporada</CardTitle>
          <CardDescription>Descuentos porcentuales aplicables en un rango de fechas.</CardDescription>
        </CardHeader>
        <CardContent className="p-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Nombre</TableHead>
                <TableHead className="text-right">Descuento</TableHead>
                <TableHead>Vigencia</TableHead>
                <TableHead>Estado</TableHead>
                {isAdmin && <TableHead className="w-44 text-right">Acciones</TableHead>}
              </TableRow>
            </TableHeader>
            <TableBody>
              {promotionsQuery.isLoading && (
                <TableRow><TableCell colSpan={5} className="text-center text-muted-foreground">Cargando…</TableCell></TableRow>
              )}
              {promotionsQuery.data?.length === 0 && (
                <TableRow><TableCell colSpan={5} className="text-center text-muted-foreground">No hay promociones registradas.</TableCell></TableRow>
              )}
              {promotionsQuery.data?.map((p) => (
                <TableRow key={p.id}>
                  <TableCell className="font-medium">{p.name}</TableCell>
                  <TableCell className="text-right">{p.discountPercentage}%</TableCell>
                  <TableCell className="text-muted-foreground">{p.startDate} → {p.endDate}</TableCell>
                  <TableCell><Badge variant={p.isActive ? 'default' : 'secondary'}>{p.isActive ? 'Activa' : 'Inactiva'}</Badge></TableCell>
                  {isAdmin && (
                    <TableCell className="text-right">
                      <div className="flex justify-end gap-2">
                        <Button variant="outline" size="sm" onClick={() => openEdit(p)}>
                          <Pencil className="size-4" /> Editar
                        </Button>
                        <Button variant="ghost" size="sm" onClick={() => statusMutation.mutate(p)}>
                          {p.isActive ? 'Desactivar' : 'Activar'}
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
            <DialogTitle>{editing ? 'Editar promoción' : 'Nueva promoción'}</DialogTitle>
            <DialogDescription>El descuento se aplica al subtotal neto de la venta.</DialogDescription>
          </DialogHeader>
          <form onSubmit={handleSubmit((v) => saveMutation.mutate(v))} className="space-y-4" noValidate>
            <div className="space-y-2">
              <Label htmlFor="promo-name">Nombre</Label>
              <Input id="promo-name" {...register('name')} />
              {errors.name && <p className="text-sm text-destructive">{errors.name.message}</p>}
            </div>
            <div className="space-y-2">
              <Label htmlFor="promo-pct">Descuento (%)</Label>
              <Input id="promo-pct" type="number" min="1" max="100" step="0.5" {...register('discountPercentage')} />
              {errors.discountPercentage && <p className="text-sm text-destructive">{errors.discountPercentage.message}</p>}
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div className="space-y-2">
                <Label htmlFor="promo-start">Desde</Label>
                <Input id="promo-start" type="date" {...register('startDate')} />
                {errors.startDate && <p className="text-sm text-destructive">{errors.startDate.message}</p>}
              </div>
              <div className="space-y-2">
                <Label htmlFor="promo-end">Hasta</Label>
                <Input id="promo-end" type="date" {...register('endDate')} />
                {errors.endDate && <p className="text-sm text-destructive">{errors.endDate.message}</p>}
              </div>
            </div>
            <div className="space-y-2">
              <Label htmlFor="promo-desc">Descripción (opcional)</Label>
              <Input id="promo-desc" {...register('description')} />
            </div>
            {saveMutation.isError && (
              <p className="text-sm text-destructive" role="alert">{getApiErrorMessage(saveMutation.error)}</p>
            )}
            <div className="flex justify-end gap-2">
              <Button type="button" variant="outline" onClick={closeDialog}>Cancelar</Button>
              <Button type="submit" disabled={saveMutation.isPending}>Guardar</Button>
            </div>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  )
}
