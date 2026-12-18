import { useState } from 'react'
import { NavLink, Outlet, useNavigate } from 'react-router'
import { Cake, KeyRound, LogOut } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ChangePasswordDialog } from '@/features/auth/ChangePasswordDialog'
import { authService } from '@/services/authService'
import { useAuthStore, useIsAdmin } from '@/stores/authStore'
import { cn } from '@/lib/utils'

/** Enlace de navegación activo: resaltado rosa de la paleta. */
const navLinkClass = ({ isActive }: { isActive: boolean }) =>
  cn(
    'rounded-md px-3 py-1.5 text-sm font-medium text-muted-foreground transition-colors hover:bg-pink-50 hover:text-pink-700',
    isActive && 'bg-pink-100 text-pink-700 hover:bg-pink-100',
  )

/** Layout de las páginas autenticadas: barra superior + contenido. */
export function AppLayout() {
  const user = useAuthStore((state) => state.user)
  const isAdmin = useIsAdmin()
  const logout = useAuthStore((state) => state.logout)
  const navigate = useNavigate()
  const [passwordDialogOpen, setPasswordDialogOpen] = useState(false)

  const handleLogout = async () => {
    try {
      await authService.logout(useAuthStore.getState().refreshToken)
    } catch {
      // Si el servidor no responde, igual cerramos la sesión local.
    }
    logout()
    navigate('/login')
  }

  return (
    <div className="min-h-screen bg-gradient-to-b from-pink-50/60 via-background to-sky-50/60">
      <header className="sticky top-0 z-40 border-b bg-white/80 backdrop-blur">
        <div className="mx-auto flex h-14 max-w-6xl items-center justify-between px-4">
          <div className="flex items-center gap-6">
            <span className="flex items-center gap-2 text-lg font-semibold">
              <span className="flex size-7 items-center justify-center rounded-lg bg-gradient-to-br from-pink-500 to-sky-400 text-white shadow-sm">
                <Cake className="size-4" />
              </span>
              Smart Bakery
            </span>
            <nav className="flex items-center gap-1">
              <NavLink to="/dashboard" className={navLinkClass}>
                Dashboard
              </NavLink>
              <NavLink to="/products" className={navLinkClass}>
                Productos
              </NavLink>
              <NavLink to="/categories" className={navLinkClass}>
                Categorías
              </NavLink>
              <NavLink to="/sales" className={navLinkClass}>
                Ventas
              </NavLink>
              <NavLink to="/predictions" className={navLinkClass}>
                Predicciones
              </NavLink>
              {isAdmin && (
                <>
                  <NavLink to="/promotions" className={navLinkClass}>
                    Promociones
                  </NavLink>
                  <NavLink to="/models" className={navLinkClass}>
                    Modelos
                  </NavLink>
                  <NavLink to="/users" className={navLinkClass}>
                    Usuarios
                  </NavLink>
                </>
              )}
            </nav>
          </div>

          <div className="flex items-center gap-3">
            <span className="text-sm text-muted-foreground">{user?.username}</span>
            <Badge className="bg-sky-100 text-sky-700 hover:bg-sky-100">{user?.role}</Badge>
            <Button variant="ghost" size="sm" title="Cambiar contraseña" onClick={() => setPasswordDialogOpen(true)}>
              <KeyRound className="size-4" />
            </Button>
            <Button variant="ghost" size="sm" onClick={handleLogout}>
              <LogOut className="size-4" />
              Salir
            </Button>
          </div>
        </div>
        {/* Franja decorativa rosa → azul cielo bajo el header */}
        <div className="h-0.5 bg-gradient-to-r from-pink-400 via-pink-200 to-sky-400" />
      </header>

      <main className="mx-auto max-w-6xl px-4 py-6">
        <Outlet />
      </main>

      <ChangePasswordDialog open={passwordDialogOpen} onOpenChange={setPasswordDialogOpen} />
    </div>
  )
}
