import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation } from '@tanstack/react-query'
import { Link, useNavigate } from 'react-router'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { authService } from '@/services/authService'
import { getApiErrorMessage } from '@/lib/api'

const registerSchema = z.object({
  username: z.string().min(1, 'El usuario es obligatorio.').max(100, 'Máximo 100 caracteres.'),
  email: z.string().min(1, 'El email es obligatorio.').email('Ingresa un email válido.'),
  password: z.string().min(8, 'La contraseña debe tener al menos 8 caracteres.').max(100),
})

type RegisterFormValues = z.infer<typeof registerSchema>

export function RegisterPage() {
  const navigate = useNavigate()

  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<RegisterFormValues>({ resolver: zodResolver(registerSchema) })

  const registerMutation = useMutation({
    mutationFn: authService.register,
    onSuccess: () => navigate('/login'),
  })

  return (
    <main className="flex min-h-screen items-center justify-center bg-gradient-to-br from-sky-100 via-white to-pink-100 px-4">
      <Card className="w-full max-w-sm shadow-xl">
        <CardHeader>
          <div className="mb-2 flex size-11 items-center justify-center rounded-xl bg-gradient-to-br from-sky-400 to-pink-500 text-lg font-bold text-white shadow-md">
            SB
          </div>
          <CardTitle className="text-2xl">Crear cuenta</CardTitle>
          <CardDescription>El rol inicial es Employee.</CardDescription>
        </CardHeader>
        <CardContent>
          <form onSubmit={handleSubmit((values) => registerMutation.mutate(values))} className="space-y-4" noValidate>
            <div className="space-y-2">
              <Label htmlFor="username">Usuario</Label>
              <Input id="username" autoComplete="username" {...register('username')} />
              {errors.username && <p className="text-sm text-destructive">{errors.username.message}</p>}
            </div>

            <div className="space-y-2">
              <Label htmlFor="email">Email</Label>
              <Input id="email" type="email" autoComplete="email" {...register('email')} />
              {errors.email && <p className="text-sm text-destructive">{errors.email.message}</p>}
            </div>

            <div className="space-y-2">
              <Label htmlFor="password">Contraseña</Label>
              <Input id="password" type="password" autoComplete="new-password" {...register('password')} />
              {errors.password && <p className="text-sm text-destructive">{errors.password.message}</p>}
            </div>

            {registerMutation.isError && (
              <p className="text-sm text-destructive" role="alert">
                {getApiErrorMessage(registerMutation.error, 'No se pudo crear la cuenta.')}
              </p>
            )}

            <Button type="submit" className="w-full" disabled={registerMutation.isPending}>
              {registerMutation.isPending ? 'Creando…' : 'Crear cuenta'}
            </Button>

            <p className="text-center text-sm text-muted-foreground">
              ¿Ya tienes cuenta?{' '}
              <Link to="/login" className="font-medium text-foreground underline">
                Inicia sesión
              </Link>
            </p>
          </form>
        </CardContent>
      </Card>
    </main>
  )
}
