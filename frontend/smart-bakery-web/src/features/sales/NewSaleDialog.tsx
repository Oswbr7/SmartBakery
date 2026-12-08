import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Plus, Trash2 } from 'lucide-react'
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
import { productService } from '@/services/productService'
import { saleService } from '@/services/saleService'
import { getApiErrorMessage } from '@/lib/api'
import { addToCart, calculateTotals, removeFromCart, type CartLine } from './saleCart'

const currency = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })

interface NewSaleDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
}

export function NewSaleDialog({ open, onOpenChange }: NewSaleDialogProps) {
  const queryClient = useQueryClient()
  const [cart, setCart] = useState<CartLine[]>([])
  const [selectedProductId, setSelectedProductId] = useState('')
  const [quantity, setQuantity] = useState('1')
  const [discount, setDiscount] = useState('0')

  // Solo productos activos se pueden vender.
  const productsQuery = useQuery({
    queryKey: ['products', 'sellable'],
    queryFn: () => productService.getPaged({ page: 1, pageSize: 100, isActive: true }),
    enabled: open,
  })

  const totals = calculateTotals(cart, Number(discount) || 0)

  const createMutation = useMutation({
    mutationFn: () =>
      saleService.create({
        saleDate: new Date().toISOString(),
        items: cart.map((line) => ({ productId: line.product.id, quantity: line.quantity })),
        discountAmount: Number(discount) || 0,
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['sales'] })
      handleClose()
    },
  })

  const handleClose = () => {
    setCart([])
    setSelectedProductId('')
    setQuantity('1')
    setDiscount('0')
    createMutation.reset()
    onOpenChange(false)
  }

  const handleAdd = () => {
    const product = productsQuery.data?.items.find((p) => p.id === selectedProductId)
    const qty = Number(quantity)

    if (!product || !Number.isInteger(qty) || qty <= 0) return

    setCart(addToCart(cart, product, qty))
    setSelectedProductId('')
    setQuantity('1')
  }

  return (
    <Dialog open={open} onOpenChange={(value) => (value ? onOpenChange(true) : handleClose())}>
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle>Nueva venta</DialogTitle>
          <DialogDescription>
            Selecciona los productos y cantidades. Los totales finales los calcula el servidor.
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4">
          <div className="flex items-end gap-2">
            <div className="flex-1 space-y-2">
              <Label htmlFor="sale-product">Producto</Label>
              <Select value={selectedProductId} onValueChange={setSelectedProductId}>
                <SelectTrigger id="sale-product">
                  <SelectValue placeholder="Selecciona un producto" />
                </SelectTrigger>
                <SelectContent>
                  {productsQuery.data?.items.map((product) => (
                    <SelectItem key={product.id} value={product.id}>
                      {product.name} — {currency.format(product.price)}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>

            <div className="w-24 space-y-2">
              <Label htmlFor="sale-quantity">Cantidad</Label>
              <Input
                id="sale-quantity"
                type="number"
                min="1"
                step="1"
                value={quantity}
                onChange={(event) => setQuantity(event.target.value)}
              />
            </div>

            <Button type="button" variant="outline" onClick={handleAdd} disabled={!selectedProductId}>
              <Plus className="size-4" />
              Agregar
            </Button>
          </div>

          {cart.length > 0 ? (
            <div className="rounded-md border">
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b text-left text-muted-foreground">
                    <th className="px-3 py-2 font-medium">Producto</th>
                    <th className="px-3 py-2 text-right font-medium">Precio</th>
                    <th className="px-3 py-2 text-right font-medium">Cant.</th>
                    <th className="px-3 py-2 text-right font-medium">Importe</th>
                    <th className="w-10" />
                  </tr>
                </thead>
                <tbody>
                  {cart.map((line) => (
                    <tr key={line.product.id} className="border-b last:border-0">
                      <td className="px-3 py-2">{line.product.name}</td>
                      <td className="px-3 py-2 text-right">{currency.format(line.product.price)}</td>
                      <td className="px-3 py-2 text-right">{line.quantity}</td>
                      <td className="px-3 py-2 text-right">
                        {currency.format(line.product.price * line.quantity)}
                      </td>
                      <td className="px-1">
                        <Button
                          type="button"
                          variant="ghost"
                          size="sm"
                          onClick={() => setCart(removeFromCart(cart, line.product.id))}
                        >
                          <Trash2 className="size-4 text-destructive" />
                        </Button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : (
            <p className="rounded-md border border-dashed px-3 py-6 text-center text-sm text-muted-foreground">
              Agrega productos para armar la venta.
            </p>
          )}

          <div className="flex items-end justify-between gap-4">
            <div className="w-40 space-y-2">
              <Label htmlFor="sale-discount">Descuento</Label>
              <Input
                id="sale-discount"
                type="number"
                min="0"
                step="0.01"
                value={discount}
                onChange={(event) => setDiscount(event.target.value)}
              />
            </div>

            <dl className="space-y-1 text-sm">
              <div className="flex justify-between gap-8">
                <dt className="text-muted-foreground">Subtotal</dt>
                <dd>{currency.format(totals.subtotal)}</dd>
              </div>
              <div className="flex justify-between gap-8">
                <dt className="text-muted-foreground">Descuento</dt>
                <dd>-{currency.format(totals.discount)}</dd>
              </div>
              <div className="flex justify-between gap-8 text-base font-semibold">
                <dt>Total</dt>
                <dd>{currency.format(totals.total)}</dd>
              </div>
            </dl>
          </div>

          {createMutation.isError && (
            <p className="text-sm text-destructive" role="alert">
              {getApiErrorMessage(createMutation.error, 'No se pudo registrar la venta.')}
            </p>
          )}

          <div className="flex justify-end gap-2">
            <Button type="button" variant="outline" onClick={handleClose}>
              Cancelar
            </Button>
            <Button
              type="button"
              disabled={cart.length === 0 || createMutation.isPending}
              onClick={() => createMutation.mutate()}
            >
              {createMutation.isPending ? 'Registrando…' : 'Registrar venta'}
            </Button>
          </div>
        </div>
      </DialogContent>
    </Dialog>
  )
}
