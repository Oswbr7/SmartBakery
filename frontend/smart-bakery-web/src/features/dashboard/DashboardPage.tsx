import { useState, type ComponentType } from 'react'
import { useQuery } from '@tanstack/react-query'
import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  Legend,
  Line,
  LineChart,
  Pie,
  PieChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts'
import { CalendarDays, CircleDollarSign, Package, PiggyBank, ShoppingCart } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { NativeSelect } from '@/components/ui/native-select'
import { dashboardService } from '@/services/dashboardService'
import { predictionService } from '@/services/predictionService'
import { getApiErrorMessage } from '@/lib/api'
import { api } from '@/lib/api'
import type { DashboardSummaryDto } from '@/types/dashboard'

const currency = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })

// Paleta rosa + azul cielo para las gráficas.
const CHART_COLORS = ['#ec4899', '#38bdf8', '#f472b6', '#0ea5e9', '#f9a8d4', '#7dd3fc', '#be185d']

// Rango de fechas para las gráficas (7/30/90 días hacia atrás, en UTC).
const RANGES = [
  { label: 'Últimos 7 días', days: 7 },
  { label: 'Últimos 30 días', days: 30 },
  { label: 'Últimos 90 días', days: 90 },
] as const

function rangeParams(days: number) {
  const to = new Date()
  const from = new Date(to)
  from.setDate(from.getDate() - days)
  return { from: from.toISOString(), to: to.toISOString() }
}

const TOMORROW = new Date(Date.now() + 86400000).toISOString().slice(0, 10)

function formatDay(isoDate: string): string {
  return new Date(`${isoDate}T00:00:00Z`).toLocaleDateString('es-MX', { day: '2-digit', month: 'short' })
}

function KpiCard({
  title,
  value,
  icon: Icon,
  iconClassName,
}: {
  title: string
  value: string
  icon: ComponentType<{ className?: string }>
  iconClassName: string
}) {
  return (
    <Card>
      <CardHeader className="flex flex-row items-center justify-between pb-2">
        <CardDescription>{title}</CardDescription>
        <span className={`flex size-8 items-center justify-center rounded-lg ${iconClassName}`}>
          <Icon className="size-4" />
        </span>
      </CardHeader>
      <CardContent>
        <p className="text-2xl font-semibold">{value}</p>
      </CardContent>
    </Card>
  )
}

export function DashboardPage() {
  const [rangeDays, setRangeDays] = useState<number>(30)
  const range = rangeParams(rangeDays)

  const summaryQuery = useQuery({
    queryKey: ['dashboard', 'summary'],
    queryFn: dashboardService.getSummary,
  })

  const overTimeQuery = useQuery({
    queryKey: ['dashboard', 'sales-over-time', rangeDays],
    queryFn: () => dashboardService.getSalesOverTime(range),
  })

  const topProductsQuery = useQuery({
    queryKey: ['dashboard', 'top-products', rangeDays],
    queryFn: () => dashboardService.getTopProducts(range),
  })

  const byCategoryQuery = useQuery({
    queryKey: ['dashboard', 'sales-by-category', rangeDays],
    queryFn: () => dashboardService.getSalesByCategory(range),
  })

  const summary: DashboardSummaryDto | undefined = summaryQuery.data
  const hasSales = (overTimeQuery.data?.length ?? 0) > 0

  // Demanda predicha para mañana de los 5 productos más vendidos.
  const topProductIds = (topProductsQuery.data ?? []).slice(0, 5).map((p) => p.productId)
  const tomorrow = TOMORROW
  const tomorrowLabel = new Date(`${tomorrow}T00:00:00`).toLocaleDateString('es-MX', { dateStyle: 'full' })

  const predictionsQuery = useQuery({
    queryKey: ['predictions', 'batch', tomorrow, topProductIds.join(',')],
    queryFn: () => predictionService.createBatch(tomorrow, topProductIds),
    enabled: topProductIds.length > 0,
    staleTime: 5 * 60 * 1000,
    retry: false,
  })

  // Plan de producción: cruza el pronóstico de 7 días contra el stock actual.
  const weeklyForecastQuery = useQuery({
    queryKey: ['predictions', 'production-plan', 7],
    queryFn: async () => {
      const { data } = await api.get<{
        days: number
        modelVersion: string
        items: { productId: string; productName: string; stock: number; forecastQuantity: number; requiredProduction: number }[]
      }>('/api/v1/predictions/production-plan', { params: { days: 7 } })
      return data
    },
    staleTime: 5 * 60 * 1000,
    retry: false,
  })

  // Serie diaria de unidades reales vs predichas (últimos 14 días).
  const comparisonQuery = useQuery({
    queryKey: ['predictions', 'comparison', 14],
    queryFn: async () => {
      const { data } = await api.get<{ date: string; actualQuantity: number; predictedQuantity: number }[]>(
        '/api/v1/predictions/comparison',
        { params: { days: 14 } },
      )
      return data
    },
    staleTime: 5 * 60 * 1000,
    retry: false,
  })

  const chartError =
    overTimeQuery.isError || topProductsQuery.isError || byCategoryQuery.isError
      ? getApiErrorMessage(overTimeQuery.error ?? topProductsQuery.error ?? byCategoryQuery.error)
      : null

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Dashboard</h1>
          <p className="text-sm text-muted-foreground">Resumen de la operación de la pastelería.</p>
        </div>
        <NativeSelect
          aria-label="Rango de fechas"
          className="w-44"
          value={rangeDays}
          onChange={(event) => setRangeDays(Number(event.target.value))}
        >
          {RANGES.map((option) => (
            <option key={option.days} value={option.days}>
              {option.label}
            </option>
          ))}
        </NativeSelect>
      </div>

      {summaryQuery.isError && (
        <p className="text-sm text-destructive" role="alert">
          {getApiErrorMessage(summaryQuery.error, 'No se pudieron cargar los KPIs.')}
        </p>
      )}

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-5">
        <KpiCard
          title="Ventas hoy"
          value={summary ? String(summary.salesToday) : '—'}
          icon={ShoppingCart}
          iconClassName="bg-pink-100 text-pink-600"
        />
        <KpiCard
          title="Ingresos hoy"
          value={summary ? currency.format(summary.revenueToday) : '—'}
          icon={CircleDollarSign}
          iconClassName="bg-sky-100 text-sky-600"
        />
        <KpiCard
          title="Ventas del mes"
          value={summary ? String(summary.salesThisMonth) : '—'}
          icon={CalendarDays}
          iconClassName="bg-rose-100 text-rose-600"
        />
        <KpiCard
          title="Ingresos del mes"
          value={summary ? currency.format(summary.revenueThisMonth) : '—'}
          icon={PiggyBank}
          iconClassName="bg-cyan-100 text-cyan-600"
        />
        <KpiCard
          title="Productos activos"
          value={summary ? String(summary.activeProducts) : '—'}
          icon={Package}
          iconClassName="bg-fuchsia-100 text-fuchsia-600"
        />
      </div>

      {chartError && (
        <p className="text-sm text-destructive" role="alert">
          {chartError}
        </p>
      )}

      {!chartError && !hasSales && !overTimeQuery.isLoading && (
        <Card>
          <CardContent className="py-10 text-center text-sm text-muted-foreground">
            No hay ventas registradas en este rango. Registra una venta para ver las gráficas.
          </CardContent>
        </Card>
      )}

      {hasSales && (
        <>
          <Card>
            <CardHeader>
              <CardTitle>Ventas en el tiempo</CardTitle>
              <CardDescription>Ingresos por día.</CardDescription>
            </CardHeader>
            <CardContent className="h-72">
              <ResponsiveContainer width="100%" height="100%">
                <LineChart data={overTimeQuery.data} margin={{ top: 4, right: 12, left: 12, bottom: 0 }}>
                  <CartesianGrid strokeDasharray="3 3" />
                  <XAxis dataKey="date" tickFormatter={formatDay} fontSize={12} />
                  <YAxis tickFormatter={(value: number) => currency.format(value)} fontSize={12} width={80} />
                  <Tooltip
                    formatter={(value) => [currency.format(Number(value)), 'Ingresos']}
                    labelFormatter={(label) => formatDay(String(label))}
                  />
                  <Line type="monotone" dataKey="revenue" stroke="#ec4899" strokeWidth={2.5} dot={false} />
                </LineChart>
              </ResponsiveContainer>
            </CardContent>
          </Card>

          <div className="grid gap-4 lg:grid-cols-2">
            <Card>
              <CardHeader>
                <CardTitle>Productos más vendidos</CardTitle>
                <CardDescription>Unidades vendidas en el periodo.</CardDescription>
              </CardHeader>
              <CardContent className="h-64">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={topProductsQuery.data} layout="vertical" margin={{ top: 4, right: 24, left: 8, bottom: 0 }}>
                    <CartesianGrid strokeDasharray="3 3" horizontal={false} />
                    <XAxis type="number" fontSize={12} allowDecimals={false} />
                    <YAxis type="category" dataKey="productName" width={140} fontSize={12} />
                    <Tooltip formatter={(value) => [String(value), 'Unidades']} />
                    <Bar dataKey="quantitySold" fill="#38bdf8" radius={[0, 4, 4, 0]} />
                  </BarChart>
                </ResponsiveContainer>
              </CardContent>
            </Card>

            <Card>
              <CardHeader>
                <CardTitle>Ingresos por categoría</CardTitle>
                <CardDescription>Distribución en el periodo.</CardDescription>
              </CardHeader>
              <CardContent className="h-64">
                <ResponsiveContainer width="100%" height="100%">
                  <PieChart>
                    <Pie
                      data={byCategoryQuery.data}
                      dataKey="revenue"
                      nameKey="categoryName"
                      innerRadius={55}
                      outerRadius={90}
                    >
                      {byCategoryQuery.data?.map((entry, index) => (
                        <Cell key={entry.categoryId} fill={CHART_COLORS[index % CHART_COLORS.length]} />
                      ))}
                    </Pie>
                    <Tooltip formatter={(value) => currency.format(Number(value))} />
                    <Legend />
                  </PieChart>
                </ResponsiveContainer>
              </CardContent>
            </Card>

            <Card>
              <CardHeader>
                <CardTitle>Demanda predicha para mañana</CardTitle>
                <CardDescription>
                  Unidades estimadas por el modelo ML para {tomorrowLabel}.
                </CardDescription>
              </CardHeader>
              <CardContent>
                {predictionsQuery.isLoading && (
                  <p className="text-sm text-muted-foreground">Calculando predicciones…</p>
                )}
                {predictionsQuery.isError && (
                  <p className="text-sm text-muted-foreground">
                    El servicio de predicciones no está disponible. Inicia el ML service en el puerto 8000.
                  </p>
                )}
                {predictionsQuery.data && (
                  <div className="space-y-3">
                    <div className="space-y-2">
                      {predictionsQuery.data.predictions.map((item) => {
                        const name = topProductsQuery.data?.find((p) => p.productId === item.productId)?.productName ?? item.productId
                        return (
                          <div key={item.productId} className="flex items-center justify-between rounded-md bg-pink-50/70 px-3 py-2">
                            <span className="text-sm font-medium">{name}</span>
                            <span className="text-sm font-semibold text-pink-700">
                              {item.predictedQuantity.toFixed(1)} uds.
                            </span>
                          </div>
                        )
                      })}
                    </div>
                    <Badge className="bg-sky-100 text-sky-700 hover:bg-sky-100">
                      Modelo {predictionsQuery.data.predictions[0]?.modelVersion}
                    </Badge>
                  </div>
                )}
              </CardContent>
            </Card>
          </div>

          <Card>
            <CardHeader>
              <CardTitle>Plan de producción — próximos 7 días</CardTitle>
              <CardDescription>
                Unidades estimadas por el modelo menos el stock disponible: lo que necesitas hornear.
              </CardDescription>
            </CardHeader>
            <CardContent>
              {weeklyForecastQuery.isLoading && (
                <p className="text-sm text-muted-foreground">Calculando plan de producción…</p>
              )}
              {weeklyForecastQuery.isError && (
                <p className="text-sm text-muted-foreground">
                  Inicia el ML service en el puerto 8000 para ver el plan de producción.
                </p>
              )}
              {weeklyForecastQuery.data && (
                <div className="space-y-4">
                  <div className="h-72">
                    <ResponsiveContainer width="100%" height="100%">
                      <BarChart
                        data={weeklyForecastQuery.data.items}
                        layout="vertical"
                        margin={{ top: 4, right: 24, left: 8, bottom: 0 }}
                      >
                        <CartesianGrid strokeDasharray="3 3" horizontal={false} />
                        <XAxis type="number" fontSize={12} />
                        <YAxis type="category" dataKey="productName" width={180} fontSize={12} />
                        <Tooltip formatter={(value) => [`${Number(value).toFixed(0)} uds.`, 'Por hornear']} />
                        <Bar dataKey="requiredProduction" fill="#ec4899" radius={[0, 4, 4, 0]} />
                      </BarChart>
                    </ResponsiveContainer>
                  </div>
                  <div className="flex flex-wrap gap-2">
                    {weeklyForecastQuery.data.items
                      .filter((p) => p.requiredProduction > 0)
                      .slice(0, 4)
                      .map((p) => (
                        <Badge key={p.productId} className="bg-pink-100 text-pink-700 hover:bg-pink-100">
                          {p.productName}: hornear {p.requiredProduction} uds. (stock {p.stock} · demanda {p.forecastQuantity.toFixed(0)})
                        </Badge>
                      ))}
                    <Badge className="bg-sky-100 text-sky-700 hover:bg-sky-100">
                      Modelo {weeklyForecastQuery.data.modelVersion}
                    </Badge>
                  </div>
                </div>
              )}
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Precisión del modelo: Predicho vs Real (14 días)</CardTitle>
              <CardDescription>Unidades totales vendidas al día frente a lo que estimó el modelo.</CardDescription>
            </CardHeader>
            <CardContent className="h-64">
              {comparisonQuery.isError ? (
                <p className="text-sm text-muted-foreground">No se pudo cargar la comparación predicho vs real.</p>
              ) : (
                <ResponsiveContainer width="100%" height="100%">
                  <LineChart data={comparisonQuery.data} margin={{ top: 4, right: 12, left: 12, bottom: 0 }}>
                    <CartesianGrid strokeDasharray="3 3" />
                    <XAxis dataKey="date" tickFormatter={formatDay} fontSize={12} />
                    <YAxis fontSize={12} allowDecimals={false} />
                    <Tooltip labelFormatter={(label) => formatDay(String(label))} />
                    <Legend />
                    <Line type="monotone" dataKey="actualQuantity" name="Ventas reales" stroke="#38bdf8" strokeWidth={2.5} dot={false} />
                    <Line type="monotone" dataKey="predictedQuantity" name="Predicho" stroke="#ec4899" strokeWidth={2} strokeDasharray="5 5" dot={false} />
                  </LineChart>
                </ResponsiveContainer>
              )}
            </CardContent>
          </Card>
        </>
      )}
    </div>
  )
}
