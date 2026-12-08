import { render, screen } from '@testing-library/react'
import App from '@/App'

// Sin sesión activa, la ruta raíz redirige al login.
it('redirects to the login page when there is no session', async () => {
  render(<App />)

  expect(await screen.findByRole('button', { name: /iniciar sesión/i })).toBeInTheDocument()
  expect(screen.getByLabelText(/email/i)).toBeInTheDocument()
})
