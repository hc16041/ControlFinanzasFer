import { useEffect, useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { errorMessage } from '../api/client'
import { useAuth } from '../auth'

export function Login() {
  const { status, login } = useAuth()
  const navigate = useNavigate()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    if (status === 'authenticated') {
      navigate('/movimientos', { replace: true })
    }
  }, [status, navigate])

  async function submit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    if (!email.trim() || !password) {
      setError('Ingresá tu correo y contraseña.')
      return
    }
    setBusy(true)
    try {
      await login(email.trim(), password)
      navigate('/movimientos', { replace: true })
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="login-screen">
      <form className="login-card" onSubmit={submit} noValidate>
        <div className="brand login-brand">
          <span className="brand-mark" aria-hidden="true">
            CF
          </span>
          Control Finanzas Fer
        </div>
        <h1>Ingresá a tus finanzas</h1>
        <p className="muted">
          Registrá gastos, ingresos, pagos y tarjetas. Simple y en un solo lugar.
        </p>
        <label className="field">
          <span>Correo</span>
          <input
            type="email"
            autoComplete="username"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            placeholder="tu@correo.com"
            required
          />
        </label>
        <label className="field">
          <span>Contraseña</span>
          <input
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            required
          />
        </label>
        {error && (
          <p className="field-error" role="alert">
            {error}
          </p>
        )}
        <button type="submit" className="full-width" disabled={busy}>
          {busy ? 'Ingresando…' : 'Entrar'}
        </button>
      </form>
    </div>
  )
}
