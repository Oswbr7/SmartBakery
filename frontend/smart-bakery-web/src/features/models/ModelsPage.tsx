import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Check, Play, X } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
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

  const modelsQuery = useQuery({
    queryKey: ['models'],
    queryFn: modelService.getAll,
  })

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['models'] })

  const trainMutation = useMutation({ mutationFn: modelService.train, onSuccess: invalidate })
  const promoteMutation = useMutation({ mutationFn: modelService.promote, onSuccess: invalidate })
  const rejectMutation = useMutation({ mutationFn: modelService.reject, onSuccess: invalidate })

  const actionError =
    trainMutation.error ?? promoteMutation.error ?? rejectMutation.error
      ? getApiErrorMessage(trainMutation.error ?? promoteMutation.error ?? rejectMutation.error)
      : null

  return (
    <div className="space-y-4">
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

      <Card>
        <CardContent className="space-y-3 pt-4">
          <p className="text-sm text-muted-foreground">
            El entrenamiento genera un modelo <strong>candidato</strong> sin cambiar el activo. Solo se puede
            promover si su MAE de test es estrictamente menor que el del modelo en producción.
          </p>

          {actionError && (
            <p className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive" role="alert">
              {actionError}
            </p>
          )}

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
    </div>
  )
}
