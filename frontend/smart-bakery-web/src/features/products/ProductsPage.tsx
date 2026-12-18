import { useState } from 'react'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Eye, Pencil, Plus, Search } from 'lucide-react'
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
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { categoryService } from '@/services/categoryService'
import { productService } from '@/services/productService'
import { useIsAdmin } from '@/stores/authStore'
import { getApiErrorMessage } from '@/lib/api'
import type { ProductDto } from '@/types/api'
import { ProductFormDialog } from './ProductFormDialog'

const PAGE_SIZE = 10

// Valores especiales para los Select de filtro ("todas/todos" = sin filtro).
const ALL = 'all'

const currency = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })

export function ProductsPage() {
  const isAdmin = useIsAdmin()
  const queryClient = useQueryClient()

  const [page, setPage] = useState(1)
  const [search, setSearch] = useState('')
  const [categoryFilter, setCategoryFilter] = useState(ALL)
  const [statusFilter, setStatusFilter] = useState(ALL)

  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<ProductDto | null>(null)
  const [viewing, setViewing] = useState<ProductDto | null>(null)
  const [stockProduct, setStockProduct] = useState<ProductDto | null>(null)
  const [stockQty, setStockQty] = useState('')

  const productsQuery = useQuery({
    queryKey: ['products', page, search, categoryFilter, statusFilter],
    queryFn: () =>
      productService.getPaged({
        page,
        pageSize: PAGE_SIZE,
        search: search || undefined,
        categoryId: categoryFilter === ALL ? undefined : categoryFilter,
        isActive: statusFilter === ALL ? undefined : statusFilter === 'active',
      }),
    placeholderData: keepPreviousData,
  })

  const categoriesQuery = useQuery({
    queryKey: ['categories'],
    queryFn: () => categoryService.getAll(),
  })

  const statusMutation = useMutation({
    mutationFn: (product: ProductDto) => productService.setStatus(product.id, !product.isActive),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['products'] }),
  })

  const priceHistoryQuery = useQuery({
    queryKey: ['products', 'price-history', viewing?.id],
    queryFn: () => productService.getPriceHistory(viewing!.id),
    enabled: viewing !== null,
  })

  const stockMutation = useMutation({
    mutationFn: () => productService.receiveStock(stockProduct!.id, Number(stockQty)),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['products'] })
      setStockProduct(null)
      setStockQty('')
    },
  })

  // Al cambiar un filtro se vuelve a la primera página.
  const applyFilter = (apply: () => void) => {
    apply()
    setPage(1)
  }

  const openCreate = () => {
    setEditing(null)
    setFormOpen(true)
  }

  const openEdit = (product: ProductDto) => {
    setEditing(product)
    setFormOpen(true)
  }

  const result = productsQuery.data

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Productos</h1>
          <p className="text-sm text-muted-foreground">Catálogo de productos de la pastelería.</p>
        </div>
        {isAdmin && (
          <Button onClick={openCreate}>
            <Plus className="size-4" />
            Nuevo producto
          </Button>
        )}
      </div>

      <div className="flex flex-wrap items-center gap-2">
        <div className="relative">
          <Search className="absolute left-2.5 top-2.5 size-4 text-muted-foreground" />
          <Input
            placeholder="Buscar por nombre…"
            className="w-64 pl-8"
            value={search}
            onChange={(event) => applyFilter(() => setSearch(event.target.value))}
          />
        </div>

        <Select
          value={categoryFilter}
          onValueChange={(value) => applyFilter(() => setCategoryFilter(value))}
        >
          <SelectTrigger className="w-48">
            <SelectValue placeholder="Categoría" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todas las categorías</SelectItem>
            {categoriesQuery.data?.map((category) => (
              <SelectItem key={category.id} value={category.id}>
                {category.name}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>

        <Select value={statusFilter} onValueChange={(value) => applyFilter(() => setStatusFilter(value))}>
          <SelectTrigger className="w-40">
            <SelectValue placeholder="Estado" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todos</SelectItem>
            <SelectItem value="active">Activos</SelectItem>
            <SelectItem value="inactive">Inactivos</SelectItem>
          </SelectContent>
        </Select>
      </div>

      <Card>
        <CardContent className="p-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Nombre</TableHead>
                <TableHead>Categoría</TableHead>
                <TableHead className="text-right">Precio</TableHead>
                <TableHead className="text-right">Stock</TableHead>
                <TableHead>Estado</TableHead>
                <TableHead className="w-56 text-right">Acciones</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {productsQuery.isLoading && (
                <TableRow>
                  <TableCell colSpan={5} className="text-center text-muted-foreground">
                    Cargando productos…
                  </TableCell>
                </TableRow>
              )}

              {productsQuery.isError && (
                <TableRow>
                  <TableCell colSpan={5} className="text-center text-destructive">
                    {getApiErrorMessage(productsQuery.error, 'No se pudieron cargar los productos.')}
                  </TableCell>
                </TableRow>
              )}

              {result?.items.length === 0 && (
                <TableRow>
                  <TableCell colSpan={5} className="text-center text-muted-foreground">
                    No se encontraron productos.
                  </TableCell>
                </TableRow>
              )}

              {result?.items.map((product) => (
                <TableRow key={product.id}>
                  <TableCell className="font-medium">{product.name}</TableCell>
                  <TableCell className="text-muted-foreground">{product.categoryName}</TableCell>
                  <TableCell className="text-right">{currency.format(product.price)}</TableCell>
                  <TableCell className="text-right">
                    <Badge variant={product.stock <= 0 ? 'destructive' : 'secondary'}>{product.stock}</Badge>
                  </TableCell>
                  <TableCell>
                    <Badge variant={product.isActive ? 'default' : 'secondary'}>
                      {product.isActive ? 'Activo' : 'Inactivo'}
                    </Badge>
                  </TableCell>
                  <TableCell className="text-right">
                    <div className="flex justify-end gap-2">
                      <Button variant="outline" size="sm" onClick={() => setViewing(product)}>
                        <Eye className="size-4" />
                        Ver
                      </Button>
                      {isAdmin && (
                        <>
                          <Button variant="outline" size="sm" onClick={() => openEdit(product)}>
                            <Pencil className="size-4" />
                            Editar
                          </Button>
                          <Button variant="outline" size="sm" onClick={() => setStockProduct(product)}>
                            + Stock
                          </Button>
                          <Button
                            variant="ghost"
                            size="sm"
                            disabled={statusMutation.isPending}
                            onClick={() => statusMutation.mutate(product)}
                          >
                            {product.isActive ? 'Desactivar' : 'Activar'}
                          </Button>
                        </>
                      )}
                    </div>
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
            Página {result.page} de {result.totalPages} · {result.totalItems} productos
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

      <ProductFormDialog open={formOpen} onOpenChange={setFormOpen} product={editing} />

      <Dialog open={stockProduct !== null} onOpenChange={(open) => !open && setStockProduct(null)}>
        <DialogContent className="max-w-sm">
          <DialogHeader>
            <DialogTitle>Registrar producción</DialogTitle>
            <DialogDescription>Sumar unidades horneadas al stock de "{stockProduct?.name}".</DialogDescription>
          </DialogHeader>
          <div className="space-y-3">
            <Input type="number" min="1" placeholder="Cantidad de unidades" value={stockQty} onChange={(e) => setStockQty(e.target.value)} />
            {stockMutation.isError && (
              <p className="text-sm text-destructive">{getApiErrorMessage(stockMutation.error)}</p>
            )}
            <div className="flex justify-end gap-2">
              <Button variant="outline" onClick={() => setStockProduct(null)}>Cancelar</Button>
              <Button disabled={!stockQty || Number(stockQty) <= 0 || stockMutation.isPending} onClick={() => stockMutation.mutate()}>
                Agregar
              </Button>
            </div>
          </div>
        </DialogContent>
      </Dialog>

      <Dialog open={viewing !== null} onOpenChange={(open) => !open && setViewing(null)}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{viewing?.name}</DialogTitle>
            <DialogDescription>{viewing?.categoryName}</DialogDescription>
          </DialogHeader>
          {viewing && (
            <dl className="space-y-3 text-sm">
              <div className="flex justify-between">
                <dt className="text-muted-foreground">Precio</dt>
                <dd className="font-medium">{currency.format(viewing.price)}</dd>
              </div>
              <div className="flex justify-between">
                <dt className="text-muted-foreground">Estado</dt>
                <dd>
                  <Badge variant={viewing.isActive ? 'default' : 'secondary'}>
                    {viewing.isActive ? 'Activo' : 'Inactivo'}
                  </Badge>
                </dd>
              </div>
              <div className="flex justify-between">
                <dt className="text-muted-foreground">Descripción</dt>
                <dd>{viewing.description ?? '—'}</dd>
              </div>
              <div className="flex justify-between">
                <dt className="text-muted-foreground">Creado</dt>
                <dd>{new Date(viewing.createdAt).toLocaleString('es-MX')}</dd>
              </div>
              <div className="flex justify-between">
                <dt className="text-muted-foreground">Actualizado</dt>
                <dd>{new Date(viewing.updatedAt).toLocaleString('es-MX')}</dd>
              </div>
              {priceHistoryQuery.data && priceHistoryQuery.data.length > 0 && (
                <div className="space-y-1 border-t pt-3">
                  <dt className="text-muted-foreground">Historial de precios</dt>
                  {priceHistoryQuery.data.map((h) => (
                    <div key={h.id} className="flex justify-between text-xs">
                      <span className="text-muted-foreground">{new Date(h.changedAt).toLocaleString('es-MX')}</span>
                      <span>
                        {currency.format(h.oldPrice)} → <b className="text-pink-600">{currency.format(h.newPrice)}</b>
                      </span>
                    </div>
                  ))}
                </div>
              )}
            </dl>
          )}
        </DialogContent>
      </Dialog>
    </div>
  )
}
