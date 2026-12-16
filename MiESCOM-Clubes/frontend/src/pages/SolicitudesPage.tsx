import { useState } from 'react'
import { nombreCompleto, type EstadoInscripcion } from '../api/actividades'
import { errorMessage, isConflict } from '../api/http'
import type { GestionSession } from '../api/session'
import {
  aceptar,
  citar,
  getActividadesGestion,
  getSolicitudes,
  reincorporar,
  type Cita,
  type Solicitud,
} from '../api/solicitudes'
import { Alert, type Notice } from '../components/Alert'
import { CitaDetalle } from '../components/CitaDetalle'
import { CitaForm } from '../components/CitaForm'
import { EstadoBadge } from '../components/EstadoBadge'
import { FilterPills } from '../components/FilterPills'
import { NoInscritoBadge } from '../components/NoInscritoBadge'
import { PageHeader } from '../components/PageHeader'
import { Toast } from '../components/Toast'
import { useDatos } from '../hooks/useDatos'
import { formatDateTime } from '../utils/fecha'

type Filtro = 'TODAS' | Exclude<EstadoInscripcion, 'CANCELADA'>

const ACCION_CITAR: Partial<Record<EstadoInscripcion, string>> = {
  CITADO: 'Cambiar cita',
  NO_SE_PRESENTO: 'Dar otra cita',
}

async function cargar(signal: AbortSignal) {
  const [actividades, solicitudes] = await Promise.all([getActividadesGestion(signal), getSolicitudes(signal)])
  return { actividades, solicitudes }
}

/** Aspirantes: el responsable ve los de su actividad y la administración, los de todas. */
export function SolicitudesPage({ session }: { session: GestionSession }) {
  const { datos, setDatos, error, cargando, recargar } = useDatos(cargar)
  const [actividadId, setActividadId] = useState('')
  const [filtro, setFiltro] = useState<Filtro>('TODAS')
  const [citandoId, setCitandoId] = useState<number>()
  const [ocupadoId, setOcupadoId] = useState<number>()
  const [notice, setNotice] = useState<Notice>()

  const deActividad = (datos?.solicitudes ?? []).filter((s) => !actividadId || String(s.actividadId) === actividadId)
  const contar = (estado: EstadoInscripcion) => deActividad.filter((s) => s.estado === estado).length
  const visibles = deActividad.filter((s) => filtro === 'TODAS' || s.estado === filtro)

  /** Ejecuta la acción, reemplaza la solicitud en la lista y muestra el resultado. */
  async function ejecutar(id: number, accion: () => Promise<{ solicitud: Solicitud; notice: Notice }>) {
    setOcupadoId(id)
    setNotice(undefined)
    try {
      const { solicitud, notice: resultado } = await accion()
      setDatos((prev) => prev && { ...prev, solicitudes: prev.solicitudes.map((s) => (s.id === id ? solicitud : s)) })
      setCitandoId(undefined)
      setNotice(resultado)
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
      if (isConflict(cause)) {
        setCitandoId(undefined)
        recargar()
      }
    } finally {
      setOcupadoId(undefined)
    }
  }

  const handleCitar = (id: number, cita: Cita) =>
    ejecutar(id, async () => {
      const { inscripcion, correoEnviado } = await citar(id, cita)
      return {
        solicitud: inscripcion,
        notice: correoEnviado
          ? { tone: 'success', message: `Citaste a ${inscripcion.nombreAlumno} y le avisamos por correo.` }
          : {
              tone: 'info',
              message: `Citaste a ${inscripcion.nombreAlumno}, pero no se pudo enviar el correo. Verá la cita en «Mis solicitudes».`,
            },
      }
    })

  const handleAceptar = (id: number) =>
    ejecutar(id, async () => {
      const solicitud = await aceptar(id)
      return {
        solicitud,
        notice: { tone: 'success', message: `Aceptaste a ${solicitud.nombreAlumno} en ${nombreCompleto(solicitud)}.` },
      }
    })

  const handleReincorporar = (id: number) =>
    ejecutar(id, async () => {
      const solicitud = await reincorporar(id)
      return {
        solicitud,
        notice: {
          tone: 'success',
          message: `Reincorporaste a ${solicitud.nombreAlumno} en ${nombreCompleto(solicitud)}.`,
        },
      }
    })

  return (
    <div className="page">
      <PageHeader
        title="Solicitudes"
        text={
          session.rol === 'ADMIN'
            ? 'Aspirantes de todas las actividades.'
            : `Aspirantes de ${session.actividadNombre ?? 'tu actividad'}.`
        }
        cargando={cargando}
        onRecargar={recargar}
      />

      {error && <Alert notice={{ tone: 'error', message: error }} />}
      {!datos && cargando && <p className="muted">Cargando solicitudes…</p>}

      {datos && (
        <>
          <div className="toolbar">
            <FilterPills
              label="Filtrar por estado"
              options={[
                { id: 'TODAS', label: 'Todas', total: deActividad.length },
                { id: 'PENDIENTE', label: 'Pendientes', total: contar('PENDIENTE') },
                { id: 'CITADO', label: 'Citados', total: contar('CITADO') },
                { id: 'ACEPTADO', label: 'Aceptados', total: contar('ACEPTADO') },
                { id: 'NO_SE_PRESENTO', label: 'No se presentaron', total: contar('NO_SE_PRESENTO') },
                { id: 'BAJA_POR_FALTAS', label: 'Bajas', total: contar('BAJA_POR_FALTAS') },
              ]}
              value={filtro}
              onChange={setFiltro}
            />
            {datos.actividades.length > 1 && (
              <div className="toolbar__search">
                <label className="sr-only" htmlFor="actividad">
                  Filtrar por actividad
                </label>
                <select id="actividad" value={actividadId} onChange={(event) => setActividadId(event.target.value)}>
                  <option value="">Todas las actividades</option>
                  {datos.actividades.map((actividad) => (
                    <option key={actividad.id} value={actividad.id}>
                      {actividad.nombre}
                    </option>
                  ))}
                </select>
              </div>
            )}
          </div>

          {visibles.length === 0 && (
            <p className="card muted">
              {deActividad.length === 0 ? 'Todavía no hay solicitudes.' : 'No hay solicitudes con ese filtro.'}
            </p>
          )}

          {visibles.map((solicitud) => {
            const ocupado = ocupadoId === solicitud.id
            return (
              <article key={solicitud.id} className="card">
                <div className="item-header">
                  <div>
                    <h2>{solicitud.nombreAlumno}</h2>
                    <p className="muted">
                      Boleta {solicitud.boleta} · {nombreCompleto(solicitud)} · {formatDateTime(solicitud.solicitadaEn)}
                    </p>
                  </div>
                  <div className="badges">
                    <NoInscritoBadge inscrito={solicitud.inscrito} />
                    <EstadoBadge estado={solicitud.estado} />
                  </div>
                </div>

                <CitaDetalle inscripcion={solicitud} />
                {solicitud.aceptarAntesDe && (
                  <p className="muted">
                    Si no lo aceptas antes del {formatDateTime(solicitud.aceptarAntesDe)}, se registrará que no se
                    presentó.
                  </p>
                )}

                {solicitud.estado === 'BAJA_POR_FALTAS' &&
                  (session.rol === 'ADMIN' ? (
                    <div className="card__actions">
                      <button
                        className="button button--secondary button--small"
                        type="button"
                        disabled={ocupado}
                        onClick={() => void handleReincorporar(solicitud.id)}
                      >
                        {ocupado ? 'Guardando…' : 'Reincorporar'}
                      </button>
                    </div>
                  ) : (
                    <p className="muted">
                      No puede volver a solicitar este semestre. Si fue un error, la administración lo puede
                      reincorporar.
                    </p>
                  ))}

                {citandoId === solicitud.id ? (
                  <CitaForm
                    solicitud={solicitud}
                    enviando={ocupado}
                    onSubmit={(cita) => void handleCitar(solicitud.id, cita)}
                    onCancel={() => setCitandoId(undefined)}
                  />
                ) : (
                  solicitud.estado !== 'ACEPTADO' &&
                  solicitud.estado !== 'BAJA_POR_FALTAS' && (
                    <div className="card__actions">
                      <button
                        className="button button--secondary button--small"
                        type="button"
                        disabled={ocupado}
                        onClick={() => setCitandoId(solicitud.id)}
                      >
                        {ACCION_CITAR[solicitud.estado] ?? 'Citar a entrevista'}
                      </button>
                      {solicitud.puedeAceptar && (
                        <button
                          className="button button--primary button--small"
                          type="button"
                          disabled={ocupado}
                          onClick={() => void handleAceptar(solicitud.id)}
                        >
                          {ocupado ? 'Guardando…' : 'Aceptar'}
                        </button>
                      )}
                    </div>
                  )
                )}
              </article>
            )
          })}
        </>
      )}

      <Toast notice={notice} onClose={() => setNotice(undefined)} />
    </div>
  )
}
