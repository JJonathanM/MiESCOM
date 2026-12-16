import { useCallback, useState } from 'react'
import { Link } from 'react-router'
import type { Actividad } from '../api/actividades'
import {
  getIntegrantes,
  getLista,
  getSesiones,
  guardarLista,
  marcarSinSesion,
  type Integrante,
  type Integrantes,
  type Lista,
  type Sesion,
} from '../api/asistencia'
import { errorMessage } from '../api/http'
import { darDeBaja } from '../api/solicitudes'
import { Alert, type Notice } from '../components/Alert'
import { ConfirmButton } from '../components/ConfirmButton'
import { NoInscritoBadge } from '../components/NoInscritoBadge'
import { PorActividad } from '../components/PorActividad'
import { Toast } from '../components/Toast'
import { useDatos } from '../hooks/useDatos'
import { formatFechaLarga, formatHoras } from '../utils/fecha'

/** Pase de lista: se marca a los presentes y los demás quedan con falta. */
export function AsistenciaPage() {
  return (
    <PorActividad title="Asistencia" text="Marca a quienes asistieron; a los demás se les registra la falta.">
      {(actividad) => <AsistenciaActividad actividad={actividad} />}
    </PorActividad>
  )
}

function AsistenciaActividad({ actividad }: { actividad: Actividad }) {
  const cargar = useCallback(
    async (signal: AbortSignal) => {
      const [sesiones, integrantes] = await Promise.all([
        getSesiones(actividad.id, signal),
        getIntegrantes(actividad.id, signal),
      ])
      return { sesiones, integrantes }
    },
    [actividad.id],
  )
  const { datos, error, cargando, recargar } = useDatos(cargar)
  const [abierta, setAbierta] = useState<Sesion>()
  const [notice, setNotice] = useState<Notice>()
  const [ocupado, setOcupado] = useState(false)

  async function handleBaja({ inscripcionId, nombreAlumno }: Integrante) {
    setOcupado(true)
    setNotice(undefined)
    try {
      await darDeBaja(inscripcionId)
      setNotice({ tone: 'success', message: `Diste de baja a ${nombreAlumno}.` })
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
    } finally {
      setOcupado(false)
      recargar()
    }
  }

  if (error) {
    return <Alert notice={{ tone: 'error', message: error }} />
  }
  if (!datos) {
    return cargando ? <p className="muted">Cargando sesiones…</p> : null
  }

  if (abierta) {
    return (
      <ListaAsistencia
        sesion={abierta}
        onGuardada={({ presentes, integrantes, fecha, estado }) => {
          const dia = formatFechaLarga(fecha).toLowerCase()
          setNotice({
            tone: 'success',
            message:
              estado === 'SUSPENDIDA'
                ? `Registraste que no hubo sesión el ${dia}.`
                : `Guardaste la lista del ${dia}: ${presentes} de ${integrantes} asistieron.`,
          })
          setAbierta(undefined)
          recargar()
        }}
        onCerrar={() => setAbierta(undefined)}
      />
    )
  }

  const abrir = (sesion: Sesion) => {
    setNotice(undefined)
    setAbierta(sesion)
  }
  const pendientes = datos.sesiones.filter((s) => s.estado === 'PENDIENTE')
  const guardadas = datos.sesiones.filter((s) => s.estado !== 'PENDIENTE')

  return (
    <>
      <section className="card">
        <h2>Por pasar lista ({pendientes.length})</h2>
        {pendientes.length === 0 ? (
          <p className="muted">
            No hay listas pendientes. Las sesiones aparecen solas según el{' '}
            <Link to="/gestion/horario">horario</Link>, cuando hay integrantes aceptados.
          </p>
        ) : (
          <>
            <p className="muted">
              Guárdalas a más tardar el {formatFechaLarga(pendientes[0].limite).toLowerCase()}. Las que falten se
              cerrarán solas, con falta para todos.
            </p>
            <ul className="rows">
              {pendientes.map((sesion) => (
                <SesionRow key={`${sesion.horarioId}-${sesion.fecha}`} sesion={sesion} onAbrir={() => abrir(sesion)} />
              ))}
            </ul>
          </>
        )}
      </section>

      <PorDarDeBaja {...datos.integrantes} ocupado={ocupado} onBaja={(integrante) => void handleBaja(integrante)} />
      <TablaIntegrantes {...datos.integrantes} />

      {guardadas.length > 0 && (
        <section className="card">
          <div className="card__header">
            <h2>Listas anteriores ({guardadas.length})</h2>
            {guardadas.some((s) => !s.puedeEditar) && (
              <p className="muted">
                Puedes corregir las de esta semana. Si hay un error en una de antes, pide el cambio a la administración.
              </p>
            )}
          </div>
          <ul className="rows">
            {guardadas.map((sesion) => (
              <SesionRow key={`${sesion.horarioId}-${sesion.fecha}`} sesion={sesion} onAbrir={() => abrir(sesion)} />
            ))}
          </ul>
        </section>
      )}

      <Toast notice={notice} onClose={() => setNotice(undefined)} />
    </>
  )
}

function resultado({ estado, presentes, integrantes }: Sesion) {
  switch (estado) {
    case 'PENDIENTE':
      return `${integrantes} en la lista`
    case 'SUSPENDIDA':
      return 'No hubo sesión'
    case 'AUTOMATICA':
      return 'Nadie pasó lista: falta para todos'
    default:
      return `${presentes} de ${integrantes} asistieron`
  }
}

function SesionRow({ sesion, onAbrir }: { sesion: Sesion; onAbrir: () => void }) {
  const fecha = formatFechaLarga(sesion.fecha)
  const pendiente = sesion.estado === 'PENDIENTE'
  return (
    <li className="row">
      <div>
        <p>
          <strong>{fecha}</strong> · {formatHoras(sesion.horaInicio, sesion.horaFin)}
        </p>
        <p className="muted">
          {sesion.lugar}
          {sesion.modalidadNombre && ` · ${sesion.modalidadNombre}`} · {resultado(sesion)}
        </p>
      </div>
      {sesion.puedeEditar && (
        <button
          className={`button button--small ${pendiente ? 'button--primary' : 'button--secondary'}`}
          type="button"
          aria-label={`${pendiente ? 'Pasar lista' : 'Corregir'}: ${fecha}`}
          onClick={onAbrir}
        >
          {pendiente ? 'Pasar lista' : 'Corregir'}
        </button>
      )}
    </li>
  )
}

type PorDarDeBajaProps = Integrantes & { ocupado: boolean; onBaja: (integrante: Integrante) => void }

/** El sistema avisa quién llegó al límite de faltas seguidas; el responsable decide. */
function PorDarDeBaja({ faltasParaBaja, integrantes, ocupado, onBaja }: PorDarDeBajaProps) {
  const alumnos = integrantes.filter((i) => i.resumen.faltasSeguidas >= faltasParaBaja)
  if (alumnos.length === 0) {
    return null
  }
  return (
    <section className="card">
      <div className="card__header">
        <h2>Para dar de baja ({alumnos.length})</h2>
        <p className="muted">
          Con {faltasParaBaja} faltas seguidas procede la baja. Al confirmarla, el alumno no podrá volver a solicitar
          esta actividad hasta el próximo semestre.
        </p>
      </div>
      <ul className="rows">
        {alumnos.map((alumno) => (
          <li key={alumno.inscripcionId} className="row">
            <div>
              <p>
                <strong>{alumno.nombreAlumno}</strong>
              </p>
              <p className="muted">
                {alumno.boleta} · {alumno.resumen.faltasSeguidas} faltas seguidas
              </p>
            </div>
            <ConfirmButton
              label="Dar de baja"
              confirmLabel="Sí, dar de baja"
              ariaLabel={`Dar de baja a ${alumno.nombreAlumno}`}
              ocupado={ocupado}
              onConfirm={() => onBaja(alumno)}
            />
          </li>
        ))}
      </ul>
    </section>
  )
}

function TablaIntegrantes({ faltasParaBaja, integrantes }: Integrantes) {
  return (
    <section className="card">
      <h2>Integrantes ({integrantes.length})</h2>
      {integrantes.length === 0 ? (
        <p className="muted">
          Todavía no hay alumnos aceptados. Se aceptan en <Link to="/gestion/solicitudes">Solicitudes</Link>.
        </p>
      ) : (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Alumno</th>
                <th scope="col">Asistió</th>
                <th scope="col">Faltó</th>
                <th scope="col">Faltas seguidas</th>
              </tr>
            </thead>
            <tbody>
              {integrantes.map(({ inscripcionId, nombreAlumno, boleta, modalidadNombre, inscrito, resumen }) => (
                <tr key={inscripcionId}>
                  <th scope="row">
                    {nombreAlumno}
                    <span className="muted">
                      {boleta}
                      {modalidadNombre && ` · ${modalidadNombre}`}
                    </span>
                    <NoInscritoBadge inscrito={inscrito} />
                  </th>
                  <td>{resumen.asistencias}</td>
                  <td>{resumen.faltas}</td>
                  <td className={resumen.faltasSeguidas >= faltasParaBaja ? 'table__alerta' : undefined}>
                    {resumen.faltasSeguidas}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

type ListaAsistenciaProps = {
  sesion: Sesion
  onGuardada: (sesion: Sesion) => void
  onCerrar: () => void
}

function ListaAsistencia({ sesion, onGuardada, onCerrar }: ListaAsistenciaProps) {
  const cargar = useCallback((signal: AbortSignal) => getLista(sesion, signal), [sesion])
  const { datos, error } = useDatos(cargar)

  return (
    <section className="card">
      <div className="card__header">
        <h2>{formatFechaLarga(sesion.fecha)}</h2>
        <p className="muted">
          {formatHoras(sesion.horaInicio, sesion.horaFin)} · {sesion.lugar}
          {sesion.modalidadNombre && ` · ${sesion.modalidadNombre}`}
        </p>
      </div>
      {error && (
        <>
          <Alert notice={{ tone: 'error', message: error }} />
          <div className="card__actions">
            <button className="button button--secondary" type="button" onClick={onCerrar}>
              Volver
            </button>
          </div>
        </>
      )}
      {!datos && !error && <p className="muted">Cargando lista…</p>}
      {datos && <ListaForm lista={datos} onGuardada={onGuardada} onCerrar={onCerrar} />}
    </section>
  )
}

type ListaFormProps = Omit<ListaAsistenciaProps, 'sesion'> & { lista: Lista }

function ListaForm({ lista: { sesion, alumnos }, onGuardada, onCerrar }: ListaFormProps) {
  const [presentes, setPresentes] = useState(
    () => new Set(alumnos.filter((a) => a.presente).map((a) => a.inscripcionId)),
  )
  const [guardando, setGuardando] = useState(false)
  const [error, setError] = useState<string>()
  const faltas = alumnos.length - presentes.size

  function marcar(id: number, presente: boolean) {
    setPresentes((prev) => {
      const siguiente = new Set(prev)
      if (presente) {
        siguiente.add(id)
      } else {
        siguiente.delete(id)
      }
      return siguiente
    })
  }

  async function guardar(accion: () => Promise<Sesion>) {
    setGuardando(true)
    setError(undefined)
    try {
      onGuardada(await accion())
    } catch (cause) {
      setError(errorMessage(cause))
      setGuardando(false)
    }
  }

  return (
    <form
      className="form"
      onSubmit={(event) => {
        event.preventDefault()
        void guardar(() => guardarLista(sesion, [...presentes]))
      }}
    >
      {sesion.estado === 'SUSPENDIDA' && (
        <p className="alert alert--info">
          Se registró que no hubo sesión. Si sí hubo, marca a quienes asistieron y guarda la lista.
        </p>
      )}
      {sesion.estado === 'AUTOMATICA' && (
        <p className="alert alert--info">Nadie pasó esta lista en su semana y se cerró con falta para todos.</p>
      )}

      <div className="card__actions">
        <button
          className="button button--secondary button--small"
          type="button"
          onClick={() => setPresentes(new Set(alumnos.map((a) => a.inscripcionId)))}
        >
          Marcar a todos
        </button>
        <button className="button button--secondary button--small" type="button" onClick={() => setPresentes(new Set())}>
          Quitar marcas
        </button>
        {sesion.estado !== 'SUSPENDIDA' && (
          <ConfirmButton
            label="No hubo sesión"
            confirmLabel="Sí, no hubo sesión"
            ocupado={guardando}
            onConfirm={() => void guardar(() => marcarSinSesion(sesion))}
          />
        )}
      </div>

      <ul className="checklist">
        {alumnos.map(({ inscripcionId, nombreAlumno, boleta }) => (
          <li key={inscripcionId}>
            <label className="checklist__item">
              <input
                type="checkbox"
                checked={presentes.has(inscripcionId)}
                onChange={(event) => marcar(inscripcionId, event.target.checked)}
              />
              <span>
                {nombreAlumno}
                <span className="muted">{boleta}</span>
              </span>
            </label>
          </li>
        ))}
      </ul>

      {error && <Alert notice={{ tone: 'error', message: error }} />}

      <div className="checklist__footer">
        <p role="status">
          <strong>
            {presentes.size} de {alumnos.length} presentes.
          </strong>{' '}
          {faltas === 0 ? 'Sin faltas.' : faltas === 1 ? '1 quedará con falta.' : `${faltas} quedarán con falta.`}
        </p>
        <div className="card__actions">
          <button className="button button--primary" type="submit" disabled={guardando}>
            {guardando ? 'Guardando…' : 'Guardar lista'}
          </button>
          <button className="button button--secondary" type="button" disabled={guardando} onClick={onCerrar}>
            Cancelar
          </button>
        </div>
      </div>
    </form>
  )
}
