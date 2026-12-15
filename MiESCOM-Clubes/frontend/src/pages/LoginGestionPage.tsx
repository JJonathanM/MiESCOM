import { useState, type FormEvent } from 'react'
import { errorMessage, loginGestion, type GestionSession } from '../api/gestion'
import { Alert } from '../components/Alert'

const CUENTAS_DEMO = [
  { label: 'Presidente de Fútbol', correo: 'presidente.futbol@escom.example.edu' },
  { label: 'Presidente de Voleibol', correo: 'presidente.voleibol@escom.example.edu' },
  { label: 'Administración (todas)', correo: 'admin.clubes@escom.example.edu' },
]

export function LoginGestionPage({ onSignedIn }: { onSignedIn: (session: GestionSession) => void }) {
  const [correo, setCorreo] = useState('')
  const [password, setPassword] = useState('')
  const [submitting, setSubmitting] = useState(false)
  const [error, setError] = useState<string>()

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setError(undefined)
    setSubmitting(true)

    try {
      const session = await loginGestion(correo, password)
      onSignedIn(session)
    } catch (cause) {
      setError(errorMessage(cause))
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <main className="public-main">
      <div className="auth-page">
        <section className="card card--accent">
          <div className="card__header">
            <h1>Gestión de clubes</h1>
            <p className="muted">Acceso para presidentes de club y administración.</p>
          </div>

          {error && <Alert notice={{ tone: 'error', message: error }} />}

          <form className="form" onSubmit={handleSubmit}>
            <div className="field">
              <label htmlFor="correo">Correo institucional</label>
              <input
                id="correo"
                type="email"
                autoComplete="username"
                placeholder="usuario@escom.example.edu"
                value={correo}
                onChange={(e) => setCorreo(e.target.value)}
                required
              />
            </div>

            <div className="field">
              <label htmlFor="password">Contraseña</label>
              <input
                id="password"
                type="password"
                autoComplete="current-password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                required
              />
            </div>

            <button className="button button--primary button--block" type="submit" disabled={submitting}>
              {submitting ? 'Ingresando…' : 'Iniciar sesión'}
            </button>
          </form>

          {import.meta.env.DEV && (
            <div className="card__footer">
              <p className="card__note">Cuentas demo de desarrollo (contraseña: ClubesDemo2026!):</p>
              <div className="demo-accounts">
                {CUENTAS_DEMO.map((cuenta) => (
                  <button
                    key={cuenta.correo}
                    className="button button--secondary button--small"
                    type="button"
                    onClick={() => {
                      setCorreo(cuenta.correo)
                      setPassword('ClubesDemo2026!')
                    }}
                  >
                    {cuenta.label}
                  </button>
                ))}
              </div>
            </div>
          )}
        </section>
      </div>
    </main>
  )
}
