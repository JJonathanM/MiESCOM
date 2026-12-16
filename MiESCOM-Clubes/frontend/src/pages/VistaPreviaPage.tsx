import { useState } from 'react'
import { Link } from 'react-router'
import { errorMessage } from '../api/http'
import { loginGestion, type GestionSession } from '../api/session'
import { Alert, type Notice } from '../components/Alert'
import { VISTA_PREVIA, type CuentaDemo } from '../vistaPrevia'

/** Solo en desarrollo: entra con un clic a lo que ve cada rol. */
export function VistaPreviaPage({ onSignedIn }: { onSignedIn: (session: GestionSession) => void }) {
  const [entrando, setEntrando] = useState<string>()
  const [notice, setNotice] = useState<Notice>()

  if (!VISTA_PREVIA) {
    return null
  }
  const { cuentas, password } = VISTA_PREVIA

  async function ver({ correo }: CuentaDemo) {
    setEntrando(correo)
    setNotice(undefined)
    try {
      onSignedIn(await loginGestion(correo, password))
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
      setEntrando(undefined)
    }
  }

  return (
    <div className="preview-page page">
      <title>Vista por rol · MiESCOM Actividades</title>
      <div className="page__header">
        <h1>Qué ve cada rol</h1>
        <p className="muted">
          Elige un rol para entrar con su cuenta de prueba. Los alumnos son inventados y puedes cambiar lo que quieras:
          nada sale de tu computadora, salvo los correos si elegiste MSMail.
        </p>
      </div>

      {notice && <Alert notice={notice} />}

      <div className="preview-grid">
        {cuentas.map((cuenta) => (
          <article key={cuenta.correo} className="card card--accent activity-card">
            <h2>{cuenta.rol}</h2>
            <ul className="preview-list">
              {cuenta.puede.map((texto) => (
                <li key={texto}>{texto}</li>
              ))}
            </ul>
            <div className="activity-card__actions">
              <button
                className="button button--primary button--block"
                type="button"
                disabled={entrando !== undefined}
                onClick={() => void ver(cuenta)}
              >
                {entrando === cuenta.correo ? 'Entrando…' : `Ver como ${cuenta.label}`}
              </button>
            </div>
          </article>
        ))}
      </div>

      <p className="muted">
        Para ver la parte del alumno que solicita, <Link to="/">entra con una cuenta de MiESCOM</Link>.
      </p>
    </div>
  )
}
