import { useCallback, useEffect, useMemo, useState } from 'react'
import {
  cancelarInscripcion,
  getActividades,
  getMisInscripciones,
  solicitarInscripcion,
  type Actividad,
  type CategoriaActividad,
  type EstadoInscripcion,
  type InscripcionAlumno,
} from '../api/clubes'
import { errorMessage } from '../api/http'
import { Alert, type Notice } from '../components/Alert'

type FiltroCategoria = 'todas' | CategoriaActividad

const CATEGORIA_LABEL: Record<CategoriaActividad, string> = {
  deportiva: 'Deportiva',
  cultural: 'Cultural',
}

const ESTADO_INFO: Record<EstadoInscripcion, { label: string; badgeClass: string }> = {
  PENDIENTE: { label: 'Solicitud pendiente', badgeClass: 'badge--pending' },
  CITADO: { label: 'Citado a entrevista', badgeClass: 'badge--deportiva' },
  ACEPTADO: { label: 'Inscrito (aceptado)', badgeClass: 'badge--pending' },
  CANCELADA: { label: 'Cancelada', badgeClass: 'badge--cultural' },
}

function normalizeText(value: string): string {
  return value
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .trim()
}

function claveSolicitud(actividadId: number, modalidadId?: number | null): string {
  return modalidadId ? `${actividadId}:${modalidadId}` : String(actividadId)
}

function formatDateTime(iso: string | null) {
  if (!iso) {
    return ''
  }
  return new Intl.DateTimeFormat('es-MX', {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(new Date(iso))
}

export function ActividadesPage() {
  const [actividades, setActividades] = useState<Actividad[]>([])
  const [inscripciones, setInscripciones] = useState<InscripcionAlumno[]>([])
  const [categoria, setCategoria] = useState<FiltroCategoria>('todas')
  const [busqueda, setBusqueda] = useState('')
  const [modalidadPorActividad, setModalidadPorActividad] = useState<Record<number, number>>({})
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState<string>()
  const [busyKey, setBusyKey] = useState<string>()
  const [notice, setNotice] = useState<Notice>()

  const aplicarDatos = useCallback((catalogo: Actividad[], mias: InscripcionAlumno[]) => {
    setActividades(catalogo)
    setInscripciones(mias)
    setModalidadPorActividad((prev) => {
      const next = { ...prev }
      for (const act of catalogo) {
        if (act.modalidades.length > 0 && next[act.id] === undefined) {
          next[act.id] = act.modalidades[0].id
        }
      }
      return next
    })
  }, [])

  const cargarTodo = useCallback(async () => {
    setLoading(true)
    setLoadError(undefined)
    try {
      const [catalogo, mias] = await Promise.all([getActividades(), getMisInscripciones()])
      aplicarDatos(catalogo, mias)
    } catch (cause) {
      setLoadError(errorMessage(cause))
    } finally {
      setLoading(false)
    }
  }, [aplicarDatos])

  useEffect(() => {
    const controller = new AbortController()
    Promise.all([getActividades(controller.signal), getMisInscripciones(controller.signal)])
      .then(([catalogo, mias]) => {
        aplicarDatos(catalogo, mias)
      })
      .catch((cause) => {
        if (!controller.signal.aborted) {
          setLoadError(errorMessage(cause))
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setLoading(false)
        }
      })
    return () => controller.abort()
  }, [aplicarDatos])

  const inscripcionesPorClave = useMemo(() => {
    const mapa = new Map<string, InscripcionAlumno>()
    for (const item of inscripciones) {
      mapa.set(claveSolicitud(item.actividadId, item.modalidadId), item)
    }
    return mapa
  }, [inscripciones])

  const conteos = useMemo(() => {
    let deportivas = 0
    let culturales = 0
    for (const actividad of actividades) {
      if (actividad.categoria === 'deportiva') {
        deportivas++
      } else {
        culturales++
      }
    }
    return { todas: actividades.length, deportivas, culturales }
  }, [actividades])

  const actividadesFiltradas = useMemo(() => {
    const termino = normalizeText(busqueda)
    return actividades.filter((actividad) => {
      if (categoria !== 'todas' && actividad.categoria !== categoria) {
        return false
      }
      if (!termino) {
        return true
      }
      const textoModalidades = actividad.modalidades.map((m) => m.nombre).join(' ')
      const contenido = normalizeText(
        `${actividad.nombre} ${actividad.descripcion} ${textoModalidades}`,
      )
      return contenido.includes(termino)
    })
  }, [actividades, categoria, busqueda])

  async function handleSolicitar(actividad: Actividad, modalidadId?: number) {
    const key = claveSolicitud(actividad.id, modalidadId)
    setBusyKey(key)
    setNotice(undefined)
    try {
      const creada = await solicitarInscripcion({ actividadId: actividad.id, modalidadId })
      setInscripciones((prev) => [creada, ...prev])
      const etiqueta = creada.modalidadNombre
        ? `${creada.actividadNombre} (${creada.modalidadNombre})`
        : creada.actividadNombre
      setNotice({
        tone: 'success',
        message: `Solicitud de inscripción enviada para ${etiqueta}.`,
      })
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
    } finally {
      setBusyKey(undefined)
    }
  }

  async function handleCancelar(inscripcion: InscripcionAlumno) {
    const key = claveSolicitud(inscripcion.actividadId, inscripcion.modalidadId)
    setBusyKey(key)
    setNotice(undefined)
    try {
      await cancelarInscripcion(inscripcion.id)
      setInscripciones((prev) => prev.filter((item) => item.id !== inscripcion.id))
      const etiqueta = inscripcion.modalidadNombre
        ? `${inscripcion.actividadNombre} (${inscripcion.modalidadNombre})`
        : inscripcion.actividadNombre
      setNotice({
        tone: 'info',
        message: `Se canceló la solicitud de ${etiqueta}.`,
      })
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
    } finally {
      setBusyKey(undefined)
    }
  }

  const filtros: { id: FiltroCategoria; label: string; total: number }[] = [
    { id: 'todas', label: 'Todas', total: conteos.todas },
    { id: 'deportiva', label: 'Deportivas', total: conteos.deportivas },
    { id: 'cultural', label: 'Culturales', total: conteos.culturales },
  ]

  return (
    <div className="page">
      <title>Actividades · MiESCOM</title>

      <div className="activities-toolbar">
        <div className="page__header">
          <h1>Actividades culturales y deportivas</h1>
          <p className="muted">
            Consulta la oferta del plantel y solicita tu inscripción en las actividades que te interesen.
          </p>
        </div>

        <button
          className="button button--secondary button--small"
          type="button"
          onClick={() => void cargarTodo()}
          disabled={loading}
        >
          {loading ? 'Actualizando…' : 'Actualizar estado'}
        </button>
      </div>

      {loadError && (
        <Alert
          notice={{
            tone: 'error',
            message: `No se pudo conectar con el servicio de clubes. ${loadError}`,
          }}
        />
      )}

      {notice && (
        <div role="status" aria-live="polite">
          <Alert notice={notice} />
        </div>
      )}

      {inscripciones.length > 0 && (
        <section className="card" aria-labelledby="mis-solicitudes">
          <div className="activity-card__top">
            <h2 id="mis-solicitudes">Mis solicitudes ({inscripciones.length})</h2>
          </div>
          <ul className="requests-list">
            {inscripciones.map((item) => {
              const etiqueta = item.modalidadNombre
                ? `${item.actividadNombre} (${item.modalidadNombre})`
                : item.actividadNombre
              const estado = ESTADO_INFO[item.estado]
              const key = claveSolicitud(item.actividadId, item.modalidadId)

              return (
                <li key={item.id} className="request-item">
                  <div className="request-item__details">
                    <div className="request-item__info">
                      <span className="request-item__name">{etiqueta}</span>
                      <span className={`badge ${estado.badgeClass}`}>{estado.label}</span>
                    </div>
                    {item.estado === 'CITADO' && item.citaFechaHora && (
                      <p className="card__note">
                        Entrevista: <strong>{formatDateTime(item.citaFechaHora)}</strong> · {item.citaLugar}
                        {item.citaMensaje ? ` — ${item.citaMensaje}` : ''}
                      </p>
                    )}
                  </div>
                  {item.estado !== 'ACEPTADO' && (
                    <button
                      className="button button--small button--danger-outline"
                      type="button"
                      disabled={busyKey === key}
                      onClick={() => void handleCancelar(item)}
                    >
                      Cancelar
                    </button>
                  )}
                </li>
              )
            })}
          </ul>
        </section>
      )}

      {!loading && actividades.length > 0 && (
        <>
          <div className="activities-toolbar">
            <div className="filter-pills" role="group" aria-label="Filtrar por categoría">
              {filtros.map((filtro) => (
                <button
                  key={filtro.id}
                  className="filter-pill"
                  type="button"
                  aria-pressed={categoria === filtro.id}
                  onClick={() => setCategoria(filtro.id)}
                >
                  {filtro.label} ({filtro.total})
                </button>
              ))}
            </div>

            <div className="activities-search">
              <label className="sr-only" htmlFor="buscar-actividad">
                Buscar actividad
              </label>
              <input
                id="buscar-actividad"
                type="search"
                placeholder="Buscar actividad..."
                value={busqueda}
                onChange={(event) => setBusqueda(event.target.value)}
              />
            </div>
          </div>

          {actividadesFiltradas.length === 0 ? (
            <section className="card">
              <p className="muted">No se encontraron actividades con ese filtro.</p>
              <div>
                <button
                  className="button button--secondary button--small"
                  type="button"
                  onClick={() => {
                    setCategoria('todas')
                    setBusqueda('')
                  }}
                >
                  Mostrar todas
                </button>
              </div>
            </section>
          ) : (
            <div className="activities-grid">
              {actividadesFiltradas.map((actividad) => {
                const modalidadId =
                  actividad.modalidades.length > 0 ? modalidadPorActividad[actividad.id] : undefined
                const key = claveSolicitud(actividad.id, modalidadId)
                const solicitudActual = inscripcionesPorClave.get(key)
                const estadoInfo = solicitudActual ? ESTADO_INFO[solicitudActual.estado] : null

                return (
                  <article key={actividad.id} className="card activity-card">
                    <div className="activity-card__top">
                      <span className={`badge badge--${actividad.categoria}`}>
                        {CATEGORIA_LABEL[actividad.categoria]}
                      </span>
                      {estadoInfo && (
                        <span className={`badge ${estadoInfo.badgeClass}`}>{estadoInfo.label}</span>
                      )}
                    </div>

                    <h2>{actividad.nombre}</h2>
                    <p className="muted">{actividad.descripcion}</p>

                    {actividad.modalidades.length > 0 && (
                      <div
                        className="modality-group"
                        role="radiogroup"
                        aria-label={`Modalidad de ${actividad.nombre}`}
                      >
                        {actividad.modalidades.map((modalidad) => {
                          const seleccionada = modalidadId === modalidad.id
                          const solicitada = inscripcionesPorClave.has(
                            claveSolicitud(actividad.id, modalidad.id),
                          )
                          return (
                            <button
                              key={modalidad.id}
                              type="button"
                              role="radio"
                              aria-checked={seleccionada}
                              className={`modality-option${seleccionada ? ' modality-option--selected' : ''}`}
                              onClick={() =>
                                setModalidadPorActividad((prev) => ({
                                  ...prev,
                                  [actividad.id]: modalidad.id,
                                }))
                              }
                            >
                              <span>{modalidad.nombre}</span>
                              {solicitada && (
                                <span className="modality-option__dot" title="Con solicitud">
                                  ✓
                                </span>
                              )}
                            </button>
                          )
                        })}
                      </div>
                    )}

                    {solicitudActual?.estado === 'CITADO' && solicitudActual.citaFechaHora && (
                      <p className="card__note">
                        <strong>Cita:</strong> {formatDateTime(solicitudActual.citaFechaHora)} ·{' '}
                        {solicitudActual.citaLugar}
                      </p>
                    )}

                    <div className="activity-card__actions">
                      {!solicitudActual ? (
                        <button
                          className="button button--primary button--small button--block"
                          type="button"
                          disabled={busyKey === key}
                          onClick={() => void handleSolicitar(actividad, modalidadId)}
                        >
                          {busyKey === key ? 'Enviando…' : 'Solicitar inscripción'}
                        </button>
                      ) : solicitudActual.estado === 'ACEPTADO' ? (
                        <button className="button button--small button--block" type="button" disabled>
                          Inscripción aceptada
                        </button>
                      ) : (
                        <button
                          className="button button--small button--block button--danger-outline"
                          type="button"
                          disabled={busyKey === key}
                          onClick={() => void handleCancelar(solicitudActual)}
                        >
                          {busyKey === key ? 'Cancelando…' : 'Cancelar solicitud'}
                        </button>
                      )}
                    </div>
                  </article>
                )
              })}
            </div>
          )}
        </>
      )}
    </div>
  )
}
