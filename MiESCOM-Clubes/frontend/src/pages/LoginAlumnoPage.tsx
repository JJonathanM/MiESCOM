import { useRef, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { ApiError, errorMessage } from '../api/http'
import { BOLETA_ERROR, BOLETA_LENGTH, loginAlumno, type Session } from '../api/session'
import { Alert, type Notice } from '../components/Alert'

// Ejemplo del formato; el año 2099 no coincide con ninguna boleta real.
const BOLETA_EXAMPLE = '2099630001'

type LoginAlumnoPageProps = {
  notice?: Notice
  onSignedIn: (session: Session) => void
}

/** Los alumnos entran con su cuenta de MiESCOM. */
export function LoginAlumnoPage({ notice, onSignedIn }: LoginAlumnoPageProps) {
  const [boleta, setBoleta] = useState('')
  const [password, setPassword] = useState('')
  const [message, setMessage] = useState<Notice | undefined>(notice)
  const [isBoletaInvalid, setIsBoletaInvalid] = useState(false)
  const [isSubmitting, setIsSubmitting] = useState(false)
  const boletaRef = useRef<HTMLInputElement>(null)
  const passwordRef = useRef<HTMLInputElement>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    if (boleta.length !== BOLETA_LENGTH) {
      setIsBoletaInvalid(true)
      setMessage({ tone: 'error', message: BOLETA_ERROR })
      boletaRef.current?.focus()
      return
    }
    if (password === '') {
      setMessage({ tone: 'error', message: 'Escribe tu contraseña.' })
      passwordRef.current?.focus()
      return
    }

    setIsBoletaInvalid(false)
    setMessage(undefined)
    setIsSubmitting(true)

    try {
      onSignedIn(await loginAlumno(boleta, password))
    } catch (cause) {
      setPassword('')
      setIsBoletaInvalid(cause instanceof ApiError && cause.field === 'boleta')
      setMessage({ tone: 'error', message: errorMessage(cause) })
      setIsSubmitting(false)
    }
  }

  return (
    <div className="auth-page">
      <title>Iniciar sesión · MiESCOM Actividades</title>

      <form className="card card--accent form" onSubmit={handleSubmit} noValidate>
        <div className="card__header">
          <h1>Iniciar sesión</h1>
          <p className="muted">Entra con la misma cuenta de MiESCOM.</p>
        </div>

        {message && <Alert notice={message} />}

        <div className="field">
          <label htmlFor="boleta">Boleta</label>
          <input
            ref={boletaRef}
            id="boleta"
            name="boleta"
            inputMode="numeric"
            autoComplete="username"
            placeholder={BOLETA_EXAMPLE}
            required
            autoFocus
            aria-invalid={isBoletaInvalid}
            value={boleta}
            onChange={(event) => {
              setBoleta(event.target.value.replace(/\D/g, '').slice(0, BOLETA_LENGTH))
              setIsBoletaInvalid(false)
            }}
          />
        </div>

        <div className="field">
          <label htmlFor="password">Contraseña</label>
          <input
            ref={passwordRef}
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

        <div className="card__footer">
          <p>¿Todavía no tienes cuenta?</p>
          <Link className="button button--secondary" to="/registro">
            Registrarme
          </Link>
        </div>
      </form>

      <p className="auth-page__other">
        ¿Presides un club o eres de administración? <Link to="/gestion">Entra aquí</Link>
      </p>
    </div>
  )
}
