import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { NativeSelect } from '@/components/ui/native-select'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { userService } from '@/services/userService'
import { useAuthStore } from '@/stores/authStore'
import { getApiErrorMessage } from '@/lib/api'

export function UsersPage() {
  const queryClient = useQueryClient()
  const currentUser = useAuthStore((state) => state.user)

  const usersQuery = useQuery({ queryKey: ['users'], queryFn: userService.getAll })
  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['users'] })

  const roleMutation = useMutation({
    mutationFn: ({ id, role }: { id: string; role: 'Admin' | 'Employee' }) => userService.changeRole(id, role),
    onSuccess: invalidate,
  })
  const statusMutation = useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) => userService.setStatus(id, isActive),
    onSuccess: invalidate,
  })

  const error = roleMutation.error ?? statusMutation.error

  return (
    <div className="space-y-4">
      <div>
        <h1 className="text-2xl font-semibold">Usuarios</h1>
        <p className="text-sm text-muted-foreground">
          Administra roles y acceso al sistema. No puedes cambiar tu propio rol ni desactivarte.
        </p>
      </div>

      <Card>
        <CardHeader>
          <CardTitle>Equipo</CardTitle>
          <CardDescription>Empleados pueden vender y predecir; Administradores gestionan catálogo y modelos.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-3">
          {error && (
            <p className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive" role="alert">
              {getApiErrorMessage(error, 'No se pudo actualizar el usuario.')}
            </p>
          )}

          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Usuario</TableHead>
                <TableHead>Email</TableHead>
                <TableHead>Rol</TableHead>
                <TableHead>Estado</TableHead>
                <TableHead className="w-64 text-right">Acciones</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {usersQuery.isLoading && (
                <TableRow>
                  <TableCell colSpan={5} className="text-center text-muted-foreground">
                    Cargando usuarios…
                  </TableCell>
                </TableRow>
              )}
              {usersQuery.data?.map((user) => {
                const isSelf = user.id === currentUser?.id
                const busy = roleMutation.isPending || statusMutation.isPending
                return (
                  <TableRow key={user.id}>
                    <TableCell className="font-medium">
                      {user.username} {isSelf && <Badge variant="outline">Tú</Badge>}
                    </TableCell>
                    <TableCell className="text-muted-foreground">{user.email}</TableCell>
                    <TableCell>
                      <Badge className={user.role === 'Admin' ? 'bg-pink-100 text-pink-700 hover:bg-pink-100' : 'bg-sky-100 text-sky-700 hover:bg-sky-100'}>
                        {user.role}
                      </Badge>
                    </TableCell>
                    <TableCell>
                      <Badge variant={user.isActive ? 'default' : 'secondary'}>
                        {user.isActive ? 'Activo' : 'Inactivo'}
                      </Badge>
                    </TableCell>
                    <TableCell className="text-right">
                      <div className="flex items-center justify-end gap-2">
                        <NativeSelect
                          aria-label={`Rol de ${user.username}`}
                          className="w-32"
                          value={user.role}
                          disabled={isSelf || busy}
                          onChange={(e) => roleMutation.mutate({ id: user.id, role: e.target.value as 'Admin' | 'Employee' })}
                        >
                          <option value="Employee">Employee</option>
                          <option value="Admin">Admin</option>
                        </NativeSelect>
                        <Button
                          variant="ghost"
                          size="sm"
                          disabled={isSelf || busy}
                          onClick={() => statusMutation.mutate({ id: user.id, isActive: !user.isActive })}
                        >
                          {user.isActive ? 'Desactivar' : 'Activar'}
                        </Button>
                      </div>
                    </TableCell>
                  </TableRow>
                )
              })}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </div>
  )
}
