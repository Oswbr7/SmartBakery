import { useState } from 'react'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { NativeSelect } from '@/components/ui/native-select'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { productService } from '@/services/productService'
import { predictionService } from '@/services/predictionService'
import { getApiErrorMessage } from '@/lib/api'

const PAGE_SIZE = 10

const isoDate = (d: Date) => d.toISOString().slice(0, 10)
const TOMORROW = isoDate(new Date(Date.now() + 86400000))

export function PredictionsPage() {
  const queryClient = useQueryClient()
  const tomorrow = TOMORROW

  const [productId, setProductId] = useState('')
  const [date, setDate] = useState(tomorrow)
  const [filterProduct, setFilterProduct] = useState('')
  const [page, setPage] = useState(1)

  const productsQuery = useQuery({
    queryKey: ['products', 'active-for-prediction'],
    queryFn: () => productService.getPaged({ page: 1, pageSize: 100, isActive: true }),
  })

  const historyQuery = useQuery({
    queryKey: ['predictions', page, filterProduct],
    queryFn: () => predictionService.getPaged({ page, pageSize: PAGE_SIZE, productId: filterProduct || undefined }),
    placeholderData: keepPreviousData,
  })

  const predictMutation = useMutation({
    mutationFn: () => predictionService.create(productId, date),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['predictions'] }),
  })

  const result = historyQuery.data

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold">Predicciones</h1>
        <p className="text-sm text-muted-foreground">
          Demanda estimada por producto generada por el modelo de Machine Learning.
        </p>
      </div>

      <Card>
        <CardHeader>
          <CardTitle>Nueva predicción</CardTitle>
          <CardDescription>Selecciona un producto y la fecha a estimar.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="flex flex-wrap items-end gap-3">
            <div className="min-w-64 flex-1 space-y-2">
              <Label htmlFor="pred-product">Producto</Label>
              <NativeSelect
                id="pred-product"
                value={productId}
                onChange={(event) => setProductId(event.target.value)}
              >
                <option value="">Selecciona un producto</option>
                {productsQuery.data?.items.map((product) => (
                  <option key={product.id} value={product.id}>
                    {product.name} ({product.categoryName})
                  </option>
                ))}
              </NativeSelect>
            </div>

            <div className="w-44 space-y-2">
              <Label htmlFor="pred-date">Fecha</Label>
              <Input id="pred-date" type="date" value={date} onChange={(e) => setDate(e.target.value)} />
            </div>

            <Button
              disabled={!productId || !date || predictMutation.isPending}
              onClick={() => predictMutation.mutate()}
            >
              {predictMutation.isPending ? 'Calculando…' : 'Predecir'}
            </Button>
          </div>

          {predictMutation.isError && (
            <p className="text-sm text-destructive" role="alert">
              {getApiErrorMessage(predictMutation.error, 'No se pudo generar la predicción.')}
            </p>
          )}

          {predictMutation.data && (
            <div className="flex items-center justify-between rounded-lg border border-pink-200 bg-pink-50 px-4 py-3">
              <div>
                <p className="font-medium text-pink-900">{predictMutation.data.productName}</p>
                <p className="text-sm text-pink-700">
                  {new Date(`${predictMutation.data.predictionDate}T00:00:00`).toLocaleDateString('es-MX', {
                    dateStyle: 'full',
                  })}
                </p>
              </div>
              <div className="text-right">
                <p className="text-2xl font-semibold text-pink-700">
                  {predictMutation.data.predictedQuantity.toFixed(1)} uds.
                </p>
                <Badge variant="secondary">Modelo {predictMutation.data.modelVersion}</Badge>
              </div>
            </div>
          )}
        </CardContent>
      </Card>

      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="text-lg font-semibold">Historial de predicciones</h2>
          <NativeSelect
            aria-label="Filtrar por producto"
            className="w-64"
            value={filterProduct}
            onChange={(e) => {
              setFilterProduct(e.target.value)
              setPage(1)
            }}
          >
            <option value="">Todos los productos</option>
            {productsQuery.data?.items.map((product) => (
              <option key={product.id} value={product.id}>
                {product.name}
              </option>
            ))}
          </NativeSelect>
        </div>

        <Card>
          <CardContent className="p-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Fecha estimada</TableHead>
                  <TableHead>Producto</TableHead>
                  <TableHead className="text-right">Cantidad</TableHead>
                  <TableHead>Modelo</TableHead>
                  <TableHead>Generada</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {historyQuery.isLoading && (
                  <TableRow>
                    <TableCell colSpan={5} className="text-center text-muted-foreground">
                      Cargando historial…
                    </TableCell>
                  </TableRow>
                )}
                {result?.items.length === 0 && (
                  <TableRow>
                    <TableCell colSpan={5} className="text-center text-muted-foreground">
                      Aún no hay predicciones registradas.
                    </TableCell>
                  </TableRow>
                )}
                {result?.items.map((item) => (
                  <TableRow key={item.id}>
                    <TableCell>{new Date(`${item.predictionDate}T00:00:00`).toLocaleDateString('es-MX')}</TableCell>
                    <TableCell className="font-medium">{item.productName}</TableCell>
                    <TableCell className="text-right">{item.predictedQuantity.toFixed(1)}</TableCell>
                    <TableCell>
                      <Badge variant="secondary">{item.modelVersion}</Badge>
                    </TableCell>
                    <TableCell className="text-muted-foreground">
                      {new Date(item.createdAt).toLocaleString('es-MX')}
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
              Página {result.page} de {result.totalPages} · {result.totalItems} predicciones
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
      </div>
    </div>
  )
}
