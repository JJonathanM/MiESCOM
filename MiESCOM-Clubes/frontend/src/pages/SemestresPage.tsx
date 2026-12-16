import { useState, type FormEvent } from 'react'
import { errorMessage } from '../api/http'
import { getDiasSinClases, getPeriodos, guardarPeriodo, type DatosPeriodo, type Periodo } from '../api/periodos'
import { Alert, type Notice } from '../components/Alert'
import { DiasSinClases } from '../components/DiasSinClases'
import { PageHeader } from '../components/PageHeader'
import { Toast } from '../components/Toast'
import { useDatos } from '../hooks/useDatos'
import { formatFecha } from '../utils/fecha'

const VACIO: DatosPeriodo = { clave: '', inicio: '', fin: '', solicitudesDesde: '', solicitudesHasta: '' }

const FECHAS: { campo: Exclude<keyof DatosPeriodo, 'clave'>; label: string }[] = [
  { campo: 'inicio', label: 'Empieza el semestre' },
  { campo: 'fin', label: 'Termina el semestre' },
  { campo: 'solicitudesDesde', label: 'Abren las solicitudes' },
  { campo: 'solicitudesHasta', label: 'Cierran las solicitudes' },
]

async function cargar(signal: AbortSignal) {
  const [periodos, diasSinClases] = await Promise.all([getPeriodos(signal), getDiasSinClases(signal)])
  return { periodos, diasSinClases }
}

/** La administración registra cada semestre, cuándo se reciben solicitudes y los días sin clases. */
export function SemestresPage() {
  const { datos, error, cargando, recargar } = useDatos(cargar)
  const periodos = datos?.periodos
  const [editando, setEditando] = useState<Periodo>()
  // Cambia al guardar, para vaciar el formulario.
  const [formulario, setFormulario] = useState(0)
  const [notice, setNotice] = useState<Notice>()

  async function guardar(datos: DatosPeriodo) {
    setNotice(undefined)
    try {
      const guardado = await guardarPeriodo(datos, editando?.id)
      setNotice({ tone: 'success', message: `Guardaste el semestre ${guardado.clave}.` })
      setEditando(undefined)
      setFormulario((n) => n + 1)
      recargar()
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
    }
  }

  return (
    <div className="page">
      <PageHeader
        title="Semestres"
        text="Los horarios, las listas y las solicitudes son de un semestre."
        cargando={cargando}
        onRecargar={recargar}
      />

      {error && <Alert notice={{ tone: 'error', message: error }} />}
      {!periodos && cargando && <p className="muted">Cargando semestres…</p>}

      {datos && periodos && (
        <>
          <section className="card">
            <h2>Semestres registrados</h2>
            {periodos.length === 0 ? (
              <p className="muted">Todavía no hay ninguno. Mientras tanto, los alumnos no pueden solicitar.</p>
            ) : (
              <ul className="rows">
                {periodos.map((periodo) => (
                  <li key={periodo.id} className="row">
                    <div>
                      <p>
                        <strong>{periodo.clave}</strong> · {formatFecha(periodo.inicio)} a {formatFecha(periodo.fin)}{' '}
                        {periodo.enCurso && <span className="badge badge--citado">En curso</span>}
                      </p>
                      <p className="muted">
                        Solicitudes: {formatFecha(periodo.solicitudesDesde)} a {formatFecha(periodo.solicitudesHasta)}
                        {periodo.solicitudesAbiertas ? ' (abiertas)' : ''}
                      </p>
                    </div>
                    <button
                      className="button button--small button--secondary"
                      type="button"
                      aria-label={`Editar el semestre ${periodo.clave}`}
                      onClick={() => setEditando(periodo)}
                    >
                      Editar
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </section>

          <SemestreForm
            key={editando ? `editar-${editando.id}` : `nuevo-${formulario}`}
            periodo={editando}
            onSubmit={guardar}
            onCancelar={() => setEditando(undefined)}
          />

          <DiasSinClases dias={datos.diasSinClases} onNotice={setNotice} onCambio={recargar} />
        </>
      )}

      <Toast notice={notice} onClose={() => setNotice(undefined)} />
    </div>
  )
}

type SemestreFormProps = {
  periodo?: Periodo
  onSubmit: (datos: DatosPeriodo) => Promise<void>
  onCancelar: () => void
}

function SemestreForm({ periodo, onSubmit, onCancelar }: SemestreFormProps) {
  const [datos, setDatos] = useState<DatosPeriodo>(periodo ?? VACIO)
  const [guardando, setGuardando] = useState(false)
  const cambiar = (campo: keyof DatosPeriodo, valor: string) => setDatos((prev) => ({ ...prev, [campo]: valor }))

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setGuardando(true)
    await onSubmit(datos)
    setGuardando(false)
  }

  return (
    <form className="card form" onSubmit={(event) => void handleSubmit(event)}>
      <h2>{periodo ? `Editar el semestre ${periodo.clave}` : 'Registrar un semestre'}</h2>

      <div className="form-grid">
        <div className="field">
          <label htmlFor="clave">Clave</label>
          <input
            id="clave"
            inputMode="numeric"
            pattern="[0-9]{5}"
            title="Cinco dígitos, por ejemplo 20271"
            maxLength={5}
            placeholder="20271"
            required
            autoFocus={periodo !== undefined}
            value={datos.clave}
            onChange={(event) => cambiar('clave', event.target.value)}
          />
        </div>
        {FECHAS.map(({ campo, label }) => (
          <div key={campo} className="field">
            <label htmlFor={campo}>{label}</label>
            <input
              id={campo}
              type="date"
              required
              value={datos[campo]}
              onChange={(event) => cambiar(campo, event.target.value)}
            />
          </div>
        ))}
      </div>

      <div className="card__actions">
        <button className="button button--primary" type="submit" disabled={guardando}>
          {guardando ? 'Guardando…' : 'Guardar semestre'}
        </button>
        {periodo && (
          <button className="button button--secondary" type="button" disabled={guardando} onClick={onCancelar}>
            Cancelar
          </button>
        )}
      </div>
    </form>
  )
}
