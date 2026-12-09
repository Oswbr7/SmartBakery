import { useState } from 'react'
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
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { NativeSelect } from '@/components/ui/native-select'
import { dashboardService } from '@/services/dashboardService'
import { getApiErrorMessage } from '@/lib/api'
import type { DashboardSummaryDto } from '@/types/dashboard'

const currency = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })

const CHART_COLORS = ['#f59e0b', '#10b981', '#3b82f6', '#ef4444', '#8b5cf6', '#ec4899', '#14b8a6']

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

function formatDay(isoDate: string): string {
  return new Date(`${isoDate}T00:00:00Z`).toLocaleDateString('es-MX', { day: '2-digit', month: 'short' })
}

function KpiCard({ title, value }: { title: string; value: string }) {
  return (
    <Card>
      <CardHeader className="pb-2">
        <CardDescription>{title}</CardDescription>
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
        <KpiCard title="Ventas hoy" value={summary ? String(summary.salesToday) : '—'} />
        <KpiCard title="Ingresos hoy" value={summary ? currency.format(summary.revenueToday) : '—'} />
        <KpiCard title="Ventas del mes" value={summary ? String(summary.salesThisMonth) : '—'} />
        <KpiCard
          title="Ingresos del mes"
          value={summary ? currency.format(summary.revenueThisMonth) : '—'}
        />
        <KpiCard title="Productos activos" value={summary ? String(summary.activeProducts) : '—'} />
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
                  <Line type="monotone" dataKey="revenue" stroke="#f59e0b" strokeWidth={2} dot={false} />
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
                    <Bar dataKey="quantitySold" fill="#f59e0b" radius={[0, 4, 4, 0]} />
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
          </div>
        </>
      )}
    </div>
  )
}
