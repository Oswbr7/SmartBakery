import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Check, Play, X } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { modelService, type ModelStatus } from '@/services/modelService'
import { getApiErrorMessage } from '@/lib/api'

const STATUS_VARIANT: Record<ModelStatus, 'default' | 'secondary' | 'destructive' | 'outline'> = {
  Production: 'default',
  Candidate: 'outline',
  Rejected: 'destructive',
  Retired: 'secondary',
}

const STATUS_LABEL: Record<ModelStatus, string> = {
  Production: 'En producción',
  Candidate: 'Candidato',
  Rejected: 'Rechazado',
  Retired: 'Retirado',
}

const dateTime = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeStyle: 'short' })

export function ModelsPage() {
  const queryClient = useQueryClient()

  const modelsQuery = useQuery({ queryKey: ['models'], queryFn: modelService.getAll })
  const experimentsQuery = useQuery({ queryKey: ['models', 'experiments'], queryFn: modelService.getExperiments })
  const monitoringQuery = useQuery({ queryKey: ['models', 'monitoring'], queryFn: modelService.getMonitoring })
  const currentModelQuery = useQuery({ queryKey: ['models', 'current'], queryFn: modelService.getCurrent, retry: false })

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ['models'] })
    queryClient.invalidateQueries({ queryKey: ['predictions'] })
  }

  const trainMutation = useMutation({ mutationFn: modelService.train, onSuccess: invalidate })
  const promoteMutation = useMutation({ mutationFn: modelService.promote, onSuccess: invalidate })
  const rejectMutation = useMutation({ mutationFn: modelService.reject, onSuccess: invalidate })

  const actionError =
    trainMutation.error ?? promoteMutation.error ?? rejectMutation.error
      ? getApiErrorMessage(trainMutation.error ?? promoteMutation.error ?? rejectMutation.error)
      : null

  const monitoring = monitoringQuery.data

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Modelos</h1>
          <p className="text-sm text-muted-foreground">
            Entrena candidatos y promuévelos a producción si mejoran el MAE del modelo actual.
          </p>
        </div>
        <Button onClick={() => trainMutation.mutate()} disabled={trainMutation.isPending}>
          <Play className="size-4" />
          {trainMutation.isPending ? 'Entrenando…' : 'Entrenar candidato'}
        </Button>
      </div>

      {actionError && (
        <p className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive" role="alert">
          {actionError}
        </p>
      )}

      <Card>
        <CardHeader>
          <CardTitle>Monitoreo en producción (predicho vs real)</CardTitle>
          <CardDescription>Precisión del modelo sobre predicciones con fecha pasada o de hoy.</CardDescription>
        </CardHeader>
        <CardContent>
          {monitoring?.comparedPredictions === 0 && (
            <p className="text-sm text-muted-foreground">
              Aún no hay predicciones de fechas pasadas para comparar contra ventas reales.
            </p>
          )}
          {monitoring && monitoring.comparedPredictions > 0 && (
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
              <div>
                <p className="text-sm text-muted-foreground">MAE real</p>
                <p className="text-xl font-semibold">{monitoring.mae?.toFixed(2)} uds.</p>
              </div>
              <div>
                <p className="text-sm text-muted-foreground">RMSE real</p>
                <p className="text-xl font-semibold">{monitoring.rmse?.toFixed(2)} uds.</p>
              </div>
              <div>
                <p className="text-sm text-muted-foreground">Sesgo (pred − real)</p>
                <p className="text-xl font-semibold">{monitoring.meanError?.toFixed(2)} uds.</p>
              </div>
              <div>
                <p className="text-sm text-muted-foreground">Dentro de ±1 unidad</p>
                <p className="text-xl font-semibold">{monitoring.withinOneUnitPercent?.toFixed(1)}%</p>
              </div>
            </div>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>¿Qué factores más influyen en la demanda?</CardTitle>
          <CardDescription>
            Importancia por permutación sobre el set de test: cuánto aumenta el error si se altera cada variable.
          </CardDescription>
        </CardHeader>
        <CardContent>
          {currentModelQuery.data?.featureImportance ? (
            <div className="space-y-2">
              {Object.entries(currentModelQuery.data.featureImportance)
                .sort((a, b) => b[1] - a[1])
                .slice(0, 6)
                .map(([feature, value]) => (
                  <div key={feature} className="flex items-center gap-3">
                    <span className="w-40 font-mono text-xs text-muted-foreground">{feature}</span>
                    <div className="h-2 flex-1 rounded-full bg-pink-100">
                      <div
                        className="h-2 rounded-full bg-gradient-to-r from-pink-500 to-sky-400"
                        style={{ width: `${Math.min(100, Math.max(2, value * 100))}%` }}
                      />
                    </div>
                    <span className="w-16 text-right text-xs font-medium">{value.toFixed(3)}</span>
                  </div>
                ))}
            </div>
          ) : (
            <p className="text-sm text-muted-foreground">
              Promociona un modelo entrenado con la última versión para ver la importancia de variables.
            </p>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardContent className="space-y-3 pt-4">
          <div>
            <h2 className="text-lg font-semibold">Versiones de modelos</h2>
            <p className="text-sm text-muted-foreground">
              Solo se puede promover un candidato si su MAE de test es estrictamente menor que el de producción.
            </p>
          </div>

          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Versión</TableHead>
                <TableHead>Algoritmo</TableHead>
                <TableHead>Estado</TableHead>
                <TableHead className="text-right">MAE</TableHead>
                <TableHead className="text-right">RMSE</TableHead>
                <TableHead className="text-right">R²</TableHead>
                <TableHead>Entrenado</TableHead>
                <TableHead className="w-44 text-right">Acciones</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {modelsQuery.isLoading && (
                <TableRow>
                  <TableCell colSpan={8} className="text-center text-muted-foreground">
                    Cargando modelos…
                  </TableCell>
                </TableRow>
              )}
              {modelsQuery.data?.length === 0 && (
                <TableRow>
                  <TableCell colSpan={8} className="text-center text-muted-foreground">
                    No hay modelos registrados en la base de datos. Entrena el primero.
                  </TableCell>
                </TableRow>
              )}
              {modelsQuery.data?.map((model) => (
                <TableRow key={model.id}>
                  <TableCell className="font-medium">{model.version}</TableCell>
                  <TableCell>{model.algorithm}</TableCell>
                  <TableCell>
                    <Badge variant={STATUS_VARIANT[model.status]}>{STATUS_LABEL[model.status]}</Badge>
                  </TableCell>
                  <TableCell className="text-right">{model.mae?.toFixed(3) ?? '—'}</TableCell>
                  <TableCell className="text-right">{model.rmse?.toFixed(3) ?? '—'}</TableCell>
                  <TableCell className="text-right">{model.r2?.toFixed(3) ?? '—'}</TableCell>
                  <TableCell className="text-muted-foreground">{dateTime.format(new Date(model.trainingDate))}</TableCell>
                  <TableCell className="text-right">
                    {model.status === 'Candidate' && (
                      <div className="flex justify-end gap-2">
                        <Button
                          size="sm"
                          variant="outline"
                          disabled={promoteMutation.isPending || rejectMutation.isPending}
                          onClick={() => promoteMutation.mutate(model.id)}
                        >
                          <Check className="size-4" />
                          Promover
                        </Button>
                        <Button
                          size="sm"
                          variant="ghost"
                          disabled={promoteMutation.isPending || rejectMutation.isPending}
                          onClick={() => rejectMutation.mutate(model.id)}
                        >
                          <X className="size-4 text-destructive" />
                          Rechazar
                        </Button>
                      </div>
                    )}
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Historial de experimentos</CardTitle>
          <CardDescription>Registro de cada entrenamiento: dataset, features, hiperparámetros y métricas.</CardDescription>
        </CardHeader>
        <CardContent>
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Experimento</TableHead>
                <TableHead>Versión de dataset</TableHead>
                <TableHead className="text-right">Filas</TableHead>
                <TableHead>Mejor modelo</TableHead>
                <TableHead className="text-right">Features</TableHead>
                <TableHead className="text-right">Test MAE (RF)</TableHead>
                <TableHead>Fecha</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {experimentsQuery.isLoading && (
                <TableRow>
                  <TableCell colSpan={7} className="text-center text-muted-foreground">
                    Cargando experimentos…
                  </TableCell>
                </TableRow>
              )}
              {experimentsQuery.data?.items.length === 0 && (
                <TableRow>
                  <TableCell colSpan={7} className="text-center text-muted-foreground">
                    No hay experimentos registrados todavía.
                  </TableCell>
                </TableRow>
              )}
              {experimentsQuery.data?.items.map((exp) => (
                <TableRow key={exp.id}>
                  <TableCell className="font-medium">{exp.name}</TableCell>
                  <TableCell className="font-mono text-xs text-muted-foreground">{exp.datasetVersion}</TableCell>
                  <TableCell className="text-right">{exp.rows.toLocaleString('es-MX')}</TableCell>
                  <TableCell>{exp.bestAlgorithm}</TableCell>
                  <TableCell className="text-right">{exp.features.length}</TableCell>
                  <TableCell className="text-right">{exp.metrics.random_forest?.test.mae.toFixed(3) ?? '—'}</TableCell>
                  <TableCell className="text-muted-foreground">{dateTime.format(new Date(exp.createdAt))}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </div>
  )
}
