import { useCallback, useEffect, useMemo, useState, type FormEvent } from 'react'
import {
  aceptarInscripcion,
  citarEntrevista,
  errorMessage,
  getActividadesGestion,
  getInscripcionesGestion,
  logoutGestion,
  type ActividadGestion,
  type EstadoInscripcion,
  type GestionInscripcion,
  type GestionSession,
} from '../api/gestion'
import { Alert, type Notice } from '../components/Alert'

type FiltroEstado = 'TODAS' | 'PENDIENTE' | 'CITADO' | 'ACEPTADO'

const ESTADO_LABEL: Record<EstadoInscripcion, string> = {
  PENDIENTE: 'Pendiente',
  CITADO: 'Citado a entrevista',
  ACEPTADO: 'Aceptado',
  CANCELADA: 'Cancelada',
}

function defaultDateTimeLocal() {
  const d = new Date(Date.now() + 24 * 60 * 60 * 1000)
  d.setHours(13, 0, 0, 0)
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}

function formatDateTime(iso: string | null) {
  if (!iso) {
    return ''
  }
  const date = new Date(iso)
  return new Intl.DateTimeFormat('es-MX', {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(date)
}

export function PanelGestionPage({
  session,
  onSignedOut,
}: {
  session: GestionSession
  onSignedOut: () => void
}) {
  const [actividades, setActividades] = useState<ActividadGestion[]>([])
  const [inscripciones, setInscripciones] = useState<GestionInscripcion[]>([])
  const [filtroActividadId, setFiltroActividadId] = useState<string>('')
  const [filtroEstado, setFiltroEstado] = useState<FiltroEstado>('TODAS')
  const [loading, setLoading] = useState(true)
  const [notice, setNotice] = useState<Notice>()

  // Formulario de cita abierto para una inscripción concreta
  const [citandoId, setCitandoId] = useState<number | null>(null)
  const [citaFechaHora, setCitaFechaHora] = useState(defaultDateTimeLocal)
  const [citaLugar, setCitaLugar] = useState('Sala de juntas · Edificio de Gobierno')
  const [citaMensaje, setCitaMensaje] = useState('Presentarse 10 minutos antes con credencial.')
  const [busyId, setBusyId] = useState<number | null>(null)

  const cargarDatos = useCallback(async () => {
    setLoading(true)
    try {
      const [acts, list] = await Promise.all([getActividadesGestion(), getInscripcionesGestion()])
      setActividades(acts)
      setInscripciones(list)
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    const controller = new AbortController()
    Promise.all([
      getActividadesGestion(controller.signal),
      getInscripcionesGestion({}, controller.signal),
    ])
      .then(([acts, list]) => {
        setActividades(acts)
        setInscripciones(list)
      })
      .catch((cause) => {
        if (!controller.signal.aborted) {
          setNotice({ tone: 'error', message: errorMessage(cause) })
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setLoading(false)
        }
      })
    return () => controller.abort()
  }, [])

  const inscripcionesFiltradas = useMemo(() => {
    return inscripciones.filter((item) => {
      if (filtroActividadId && String(item.actividadId) !== filtroActividadId) {
        return false
      }
      if (filtroEstado !== 'TODAS' && item.estado !== filtroEstado) {
        return false
      }
      return true
    })
  }, [inscripciones, filtroActividadId, filtroEstado])

  const conteos = useMemo(() => {
    let pendientes = 0
    let citados = 0
    let aceptados = 0
    for (const item of inscripciones) {
      if (filtroActividadId && String(item.actividadId) !== filtroActividadId) {
        continue
      }
      if (item.estado === 'PENDIENTE') pendientes++
      else if (item.estado === 'CITADO') citados++
      else if (item.estado === 'ACEPTADO') aceptados++
    }
    return {
      todas: pendientes + citados + aceptados,
      pendientes,
      citados,
      aceptados,
    }
  }, [inscripciones, filtroActividadId])

  async function handleEnviarCita(event: FormEvent, item: GestionInscripcion) {
    event.preventDefault()
    setBusyId(item.id)
    setNotice(undefined)
    try {
      const { inscripcion, correoEnviado } = await citarEntrevista(item.id, {
        fechaHora: new Date(citaFechaHora).toISOString(),
        lugar: citaLugar,
        mensaje: citaMensaje,
      })
      setInscripciones((prev) => prev.map((x) => (x.id === inscripcion.id ? inscripcion : x)))
      setCitandoId(null)
      setNotice({
        tone: 'success',
        message: correoEnviado
          ? `Se citó a ${inscripcion.nombreAlumno} (${inscripcion.boleta}) y se envió aviso por correo a Mailpit.`
          : `Se citó a ${inscripcion.nombreAlumno} (${inscripcion.boleta}). El alumno ya puede ver la cita en MiESCOM.`,
      })
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
    } finally {
      setBusyId(null)
    }
  }

  async function handleAceptar(item: GestionInscripcion) {
    setBusyId(item.id)
    setNotice(undefined)
    try {
      const actualizada = await aceptarInscripcion(item.id)
      setInscripciones((prev) => prev.map((x) => (x.id === actualizada.id ? actualizada : x)))
      if (citandoId === item.id) {
        setCitandoId(null)
      }
      setNotice({
        tone: 'success',
        message: `${actualizada.nombreAlumno} (${actualizada.boleta}) fue aceptado(a) en ${actualizada.actividadNombre}.`,
      })
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
    } finally {
      setBusyId(null)
    }
  }

  return (
    <main className="main-content" style={{ maxWidth: '68rem', marginInline: 'auto', width: '100%' }}>
      <div className="page">
        <div className="gestion-header">
          <div className="page__header">
            <h1>
              {session.rol === 'ADMIN'
                ? 'Panel de administración de clubes'
                : `Club: ${session.actividadNombre ?? 'Mi actividad'}`}
            </h1>
            <p className="muted">
              Sesión: <strong>{session.nombre}</strong> ({session.correo}) · Solo se muestra boleta y nombre del alumno.
            </p>
          </div>
          <div className="gestion-header__actions">
            <button
              className="button button--secondary button--small"
              type="button"
              onClick={() => void cargarDatos()}
              disabled={loading}
            >
              {loading ? 'Actualizando…' : 'Actualizar lista'}
            </button>
            <button
              className="button button--small sidebar__logout"
              type="button"
              onClick={() => {
                logoutGestion()
                onSignedOut()
              }}
            >
              Cerrar sesión
            </button>
          </div>
        </div>

        {notice && <Alert notice={notice} />}

        <div className="activities-toolbar">
          <div className="filter-pills" role="group" aria-label="Filtrar por estado">
            {(
              [
                ['TODAS', `Todas (${conteos.todas})`],
                ['PENDIENTE', `Pendientes (${conteos.pendientes})`],
                ['CITADO', `Citados (${conteos.citados})`],
                ['ACEPTADO', `Aceptados (${conteos.aceptados})`],
              ] as const
            ).map(([valor, etiqueta]) => (
              <button
                key={valor}
                className="filter-pill"
                type="button"
                aria-pressed={filtroEstado === valor}
                onClick={() => setFiltroEstado(valor)}
              >
                {etiqueta}
              </button>
            ))}
          </div>

          {session.rol === 'ADMIN' && actividades.length > 0 && (
            <div className="field" style={{ minWidth: '14rem' }}>
              <label className="sr-only" htmlFor="filtro-actividad">
                Filtrar por actividad
              </label>
              <select
                id="filtro-actividad"
                className="select-input"
                value={filtroActividadId}
                onChange={(e) => setFiltroActividadId(e.target.value)}
              >
                <option value="">Todas las actividades</option>
                {actividades.map((act) => (
                  <option key={act.id} value={act.id}>
                    {act.nombre}
                  </option>
                ))}
              </select>
            </div>
          )}
        </div>

        {loading && inscripciones.length === 0 ? (
          <p className="muted" role="status">
            Cargando solicitudes…
          </p>
        ) : inscripcionesFiltradas.length === 0 ? (
          <section className="card">
            <p className="muted">
              No hay solicitudes registradas con este filtro. Pide a un alumno solicitar inscripción desde MiESCOM y pulsa «Actualizar lista».
            </p>
          </section>
        ) : (
          <div className="gestion-list">
            {inscripcionesFiltradas.map((item) => {
              const badgeClass =
                item.estado === 'ACEPTADO'
                  ? 'badge--pending'
                  : item.estado === 'CITADO'
                    ? 'badge--deportiva'
                    : 'badge--cultural'

              const actividadTexto = item.modalidadNombre
                ? `${item.actividadNombre} · ${item.modalidadNombre}`
                : item.actividadNombre

              const estaCitando = citandoId === item.id
              const ocupado = busyId === item.id

              return (
                <article key={item.id} className="card">
                  <div className="activity-card__top">
                    <div>
                      <h2>
                        {item.nombreAlumno} <span className="muted">({item.boleta})</span>
                      </h2>
                      <p className="muted">
                        <strong>{actividadTexto}</strong> · Solicitada el {formatDateTime(item.solicitadaEn)}
                      </p>
                    </div>
                    <span className={`badge ${badgeClass}`}>{ESTADO_LABEL[item.estado]}</span>
                  </div>

                  {item.estado === 'CITADO' && item.citaFechaHora && (
                    <div className="alert alert--info">
                      <strong>Entrevista programada:</strong> {formatDateTime(item.citaFechaHora)} ·{' '}
                      {item.citaLugar}
                      {item.citaMensaje ? ` — "${item.citaMensaje}"` : ''}
                    </div>
                  )}

                  {item.estado !== 'ACEPTADO' && (
                    <div className="gestion-actions">
                      <button
                        className="button button--secondary button--small"
                        type="button"
                        disabled={ocupado}
                        onClick={() => setCitandoId(estaCitando ? null : item.id)}
                      >
                        {item.estado === 'CITADO' ? 'Reprogramar cita' : 'Citar a entrevista'}
                      </button>
                      <button
                        className="button button--primary button--small"
                        type="button"
                        disabled={ocupado}
                        onClick={() => void handleAceptar(item)}
                      >
                        {ocupado ? 'Guardando…' : 'Aceptar ingreso'}
                      </button>
                    </div>
                  )}

                  {estaCitando && (
                    <form className="cita-form" onSubmit={(e) => void handleEnviarCita(e, item)}>
                      <div className="cita-form__grid">
                        <div className="field">
                          <label htmlFor={`fecha-${item.id}`}>Fecha y hora</label>
                          <input
                            id={`fecha-${item.id}`}
                            type="datetime-local"
                            value={citaFechaHora}
                            onChange={(e) => setCitaFechaHora(e.target.value)}
                            required
                          />
                        </div>
                        <div className="field">
                          <label htmlFor={`lugar-${item.id}`}>Lugar</label>
                          <input
                            id={`lugar-${item.id}`}
                            type="text"
                            value={citaLugar}
                            onChange={(e) => setCitaLugar(e.target.value)}
                            required
                          />
                        </div>
                      </div>
                      <div className="field">
                        <label htmlFor={`mensaje-${item.id}`}>Mensaje para el aspirante</label>
                        <input
                          id={`mensaje-${item.id}`}
                          type="text"
                          value={citaMensaje}
                          onChange={(e) => setCitaMensaje(e.target.value)}
                        />
                      </div>
                      <div className="gestion-actions">
                        <button className="button button--primary button--small" type="submit" disabled={ocupado}>
                          {ocupado ? 'Enviando…' : 'Confirmar cita'}
                        </button>
                        <button
                          className="button button--small"
                          type="button"
                          onClick={() => setCitandoId(null)}
                        >
                          Cancelar
                        </button>
                      </div>
                    </form>
                  )}
                </article>
              )
            })}
          </div>
        )}
      </div>
    </main>
  )
}
