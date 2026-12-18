import { useState } from 'react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Eye, Plus } from 'lucide-react'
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
import { saleService } from '@/services/saleService'
import { getApiErrorMessage } from '@/lib/api'
import { NewSaleDialog } from './NewSaleDialog'

const PAGE_SIZE = 10

const currency = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })
const dateTime = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeStyle: 'short' })

/** Convierte un <input type="date"> a ISO UTC (límite del día en UTC). */
function toIso(date: string, endOfDay: boolean): string | undefined {
  if (!date) return undefined
  return `${date}T${endOfDay ? '23:59:59.999' : '00:00:00.000'}Z`
}

export function SalesPage() {
  const [page, setPage] = useState(1)
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [newSaleOpen, setNewSaleOpen] = useState(false)
  const [viewingId, setViewingId] = useState<string | null>(null)

  const salesQuery = useQuery({
    queryKey: ['sales', page, from, to],
    queryFn: () =>
      saleService.getPaged({ page, pageSize: PAGE_SIZE, from: toIso(from, false), to: toIso(to, true) }),
    placeholderData: keepPreviousData,
  })

  const saleDetailQuery = useQuery({
    queryKey: ['sales', 'detail', viewingId],
    queryFn: () => saleService.getById(viewingId!),
    enabled: viewingId !== null,
  })

  const applyFilter = (apply: () => void) => {
    apply()
    setPage(1)
  }

  const result = salesQuery.data
  const detail = saleDetailQuery.data

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Ventas</h1>
          <p className="text-sm text-muted-foreground">Historial de ventas registradas.</p>
        </div>
        <Button onClick={() => setNewSaleOpen(true)}>
          <Plus className="size-4" />
          Nueva venta
        </Button>
      </div>

      <div className="flex flex-wrap items-end gap-2">
        <div className="space-y-1">
          <Label htmlFor="sales-from" className="text-xs">Desde</Label>
          <Input
            id="sales-from"
            type="date"
            className="w-40"
            value={from}
            onChange={(event) => applyFilter(() => setFrom(event.target.value))}
          />
        </div>
        <div className="space-y-1">
          <Label htmlFor="sales-to" className="text-xs">Hasta</Label>
          <Input
            id="sales-to"
            type="date"
            className="w-40"
            value={to}
            onChange={(event) => applyFilter(() => setTo(event.target.value))}
          />
        </div>
      </div>

      <Card>
        <CardContent className="p-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Fecha</TableHead>
                <TableHead className="text-right">Artículos</TableHead>
                <TableHead className="text-right">Total</TableHead>
                <TableHead className="w-24 text-right">Acciones</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {salesQuery.isLoading && (
                <TableRow>
                  <TableCell colSpan={4} className="text-center text-muted-foreground">
                    Cargando ventas…
                  </TableCell>
                </TableRow>
              )}

              {salesQuery.isError && (
                <TableRow>
                  <TableCell colSpan={4} className="text-center text-destructive">
                    {getApiErrorMessage(salesQuery.error, 'No se pudieron cargar las ventas.')}
                  </TableCell>
                </TableRow>
              )}

              {result?.items.length === 0 && (
                <TableRow>
                  <TableCell colSpan={4} className="text-center text-muted-foreground">
                    No hay ventas en este rango de fechas.
                  </TableCell>
                </TableRow>
              )}

              {result?.items.map((sale) => (
                <TableRow key={sale.id}>
                  <TableCell className="font-medium">{dateTime.format(new Date(sale.saleDate))}</TableCell>
                  <TableCell className="text-right">{sale.itemCount}</TableCell>
                  <TableCell className="text-right">{currency.format(sale.totalAmount)}</TableCell>
                  <TableCell className="text-right">
                    <Button variant="outline" size="sm" onClick={() => setViewingId(sale.id)}>
                      <Eye className="size-4" />
                      Ver
                    </Button>
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>

      {result && result.totalPages > 1 && (
        <div className="flex items-center justify-between">
          <p className="text-sm text-muted-foreground">
            Página {result.page} de {result.totalPages} · {result.totalItems} ventas
          </p>
          <div className="flex gap-2">
            <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => setPage(page - 1)}>
              Anterior
            </Button>
            <Button
              variant="outline"
              size="sm"
              disabled={page >= result.totalPages}
              onClick={() => setPage(page + 1)}
            >
              Siguiente
            </Button>
          </div>
        </div>
      )}

      <NewSaleDialog open={newSaleOpen} onOpenChange={setNewSaleOpen} />

      <Dialog open={viewingId !== null} onOpenChange={(open) => !open && setViewingId(null)}>
        <DialogContent className="max-w-2xl">
          <DialogHeader>
            <DialogTitle>Detalle de venta</DialogTitle>
            <DialogDescription>
              {detail ? dateTime.format(new Date(detail.saleDate)) : 'Cargando…'}
            </DialogDescription>
          </DialogHeader>

          {saleDetailQuery.isError && (
            <p className="text-sm text-destructive">
              {getApiErrorMessage(saleDetailQuery.error, 'No se pudo cargar el detalle.')}
            </p>
          )}

          {detail && (
            <div className="space-y-4">
              <div className="rounded-md border">
                <table className="w-full text-sm">
                  <thead>
                    <tr className="border-b text-left text-muted-foreground">
                      <th className="px-3 py-2 font-medium">Producto</th>
                      <th className="px-3 py-2 text-right font-medium">Precio</th>
                      <th className="px-3 py-2 text-right font-medium">Cant.</th>
                      <th className="px-3 py-2 text-right font-medium">Importe</th>
                    </tr>
                  </thead>
                  <tbody>
                    {detail.items.map((item) => (
                      <tr key={item.id} className="border-b last:border-0">
                        <td className="px-3 py-2">{item.productName}</td>
                        <td className="px-3 py-2 text-right">{currency.format(item.unitPrice)}</td>
                        <td className="px-3 py-2 text-right">{item.quantity}</td>
                        <td className="px-3 py-2 text-right">{currency.format(item.subtotal)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              <dl className="ml-auto w-56 space-y-1 text-sm">
                <div className="flex justify-between">
                  <dt className="text-muted-foreground">Subtotal</dt>
                  <dd>{currency.format(detail.subtotal)}</dd>
                </div>
                <div className="flex justify-between">
                  <dt className="text-muted-foreground">
                    Descuento{detail.promotionName ? ` (${detail.promotionName})` : ''}
                  </dt>
                  <dd>-{currency.format(detail.discountAmount)}</dd>
                </div>
                <div className="flex justify-between text-base font-semibold">
                  <dt>Total</dt>
                  <dd>{currency.format(detail.totalAmount)}</dd>
                </div>
              </dl>
            </div>
          )}
        </DialogContent>
      </Dialog>
    </div>
  )
}
