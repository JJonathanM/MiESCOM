import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { errorMessage } from '../api/http'
import { loginGestion, type Session } from '../api/session'
import { Alert, type Notice } from '../components/Alert'

type LoginGestionPageProps = {
  notice?: Notice
  onSignedIn: (session: Session) => void
}

/** Responsables de actividades y administración entran con su cuenta del servicio de clubes. */
export function LoginGestionPage({ notice, onSignedIn }: LoginGestionPageProps) {
  const [correo, setCorreo] = useState('')
  const [password, setPassword] = useState('')
  const [message, setMessage] = useState<Notice | undefined>(notice)
  const [isSubmitting, setIsSubmitting] = useState(false)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setMessage(undefined)
    setIsSubmitting(true)

    try {
      onSignedIn(await loginGestion(correo, password))
    } catch (cause) {
      setPassword('')
      setMessage({ tone: 'error', message: errorMessage(cause) })
      setIsSubmitting(false)
    }
  }

  return (
    <div className="auth-page">
      <title>Gestión · MiESCOM Actividades</title>

      <form className="card card--accent form" onSubmit={handleSubmit}>
        <div className="card__header">
          <h1>Gestión de actividades</h1>
          <p className="muted">Para presidentes de club, profesores, PAE y administración.</p>
        </div>

        {message && <Alert notice={message} />}

        <div className="field">
          <label htmlFor="correo">Correo</label>
          <input
            id="correo"
            name="correo"
            type="email"
            autoComplete="username"
            required
            autoFocus
            value={correo}
            onChange={(event) => setCorreo(event.target.value)}
          />
        </div>

        <div className="field">
          <label htmlFor="password">Contraseña</label>
          <input
            id="password"
            name="password"
            type="password"
            autoComplete="current-password"
            required
            value={password}
            onChange={(event) => setPassword(event.target.value)}
          />
        </div>

        <button className="button button--primary" type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Entrando…' : 'Entrar'}
        </button>

        {import.meta.env.DEV && (
          <div className="card__footer">
            <p className="card__note">
              En desarrollo: <Link to="/vista-previa">entra con una cuenta de prueba de cada rol</Link>.
            </p>
          </div>
        )}
      </form>

      <p className="auth-page__other">
        ¿Eres alumno? <Link to="/">Entra con tu boleta</Link>
      </p>
    </div>
  )
}
