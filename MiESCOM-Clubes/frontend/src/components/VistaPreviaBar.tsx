import { useState } from 'react'
import { Link } from 'react-router'
import { errorMessage } from '../api/http'
import { loginGestion, type GestionSession, type Session } from '../api/session'
import { VISTA_PREVIA } from '../vistaPrevia'

type VistaPreviaBarProps = {
  session: Session
  onCambio: (session: GestionSession) => void
}

/** Solo en desarrollo y con una cuenta de prueba: cambia de rol sin salir de la página. */
export function VistaPreviaBar({ session, onCambio }: VistaPreviaBarProps) {
  const [ocupado, setOcupado] = useState(false)
  const [error, setError] = useState<string>()

  if (!VISTA_PREVIA || session.tipo !== 'gestion' || !VISTA_PREVIA.cuentas.some((c) => c.correo === session.correo)) {
    return null
  }
  const { cuentas, password } = VISTA_PREVIA

  async function cambiar(correo: string) {
    setOcupado(true)
    setError(undefined)
    try {
      onCambio(await loginGestion(correo, password))
    } catch (cause) {
      setError(errorMessage(cause))
    } finally {
      setOcupado(false)
    }
  }

  return (
    <aside className="preview-bar" aria-label="Vista por rol">
      <label htmlFor="vista-previa">Viendo como</label>
      <select
        id="vista-previa"
        value={session.correo}
        disabled={ocupado}
        onChange={(event) => void cambiar(event.target.value)}
      >
        {cuentas.map(({ correo, label }) => (
          <option key={correo} value={correo}>
            {label}
          </option>
        ))}
      </select>
      <Link to="/vista-previa">Qué puede hacer cada rol</Link>
      {error && <span role="alert">{error}</span>}
    </aside>
  )
}
