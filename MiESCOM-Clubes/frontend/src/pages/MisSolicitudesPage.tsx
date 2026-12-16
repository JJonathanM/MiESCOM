import { useState } from 'react'
import { Link } from 'react-router'
import {
  cancelarInscripcion,
  getActividades,
  getMisInscripciones,
  nombreCompleto,
  type Inscripcion,
} from '../api/actividades'
import { errorMessage, isConflict } from '../api/http'
import { Alert, type Notice } from '../components/Alert'
import { CitaDetalle } from '../components/CitaDetalle'
import { EstadoBadge } from '../components/EstadoBadge'
import { HorarioTexto } from '../components/HorarioTexto'
import { PageHeader } from '../components/PageHeader'
import { Toast } from '../components/Toast'
import { useDatos } from '../hooks/useDatos'
import { formatDateTime } from '../utils/fecha'

async function cargar(signal: AbortSignal) {
  const [inscripciones, actividades] = await Promise.all([getMisInscripciones(signal), getActividades(signal)])
  return { inscripciones, horarios: new Map(actividades.map((a) => [a.id, a.horarios])) }
}

/** Solicitudes del alumno: estado, cita a entrevista y, si ya fue aceptado, horario y asistencias. */
export function MisSolicitudesPage() {
  const { datos, setDatos, error, cargando, recargar } = useDatos(cargar)
  const inscripciones = datos?.inscripciones
  const [cancelandoId, setCancelandoId] = useState<number>()
  const [notice, setNotice] = useState<Notice>()

  async function cancelar(inscripcion: Inscripcion) {
    setCancelandoId(inscripcion.id)
    setNotice(undefined)
    try {
      await cancelarInscripcion(inscripcion.id)
      setDatos(
        (prev) => prev && { ...prev, inscripciones: prev.inscripciones.filter((i) => i.id !== inscripcion.id) },
      )
      setNotice({ tone: 'info', message: `Cancelaste tu solicitud para ${nombreCompleto(inscripcion)}.` })
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
      if (isConflict(cause)) {
        recargar()
      }
    } finally {
      setCancelandoId(undefined)
    }
  }

  return (
    <div className="page">
      <PageHeader
        title="Mis solicitudes"
        text="Revisa el estado de tus inscripciones y tus citas a entrevista."
        cargando={cargando}
        onRecargar={recargar}
      />

      {error && <Alert notice={{ tone: 'error', message: error }} />}
      {!inscripciones && cargando && <p className="muted">Cargando solicitudes…</p>}

      {inscripciones?.length === 0 && (
        <section className="card">
          <p className="muted">Todavía no tienes solicitudes.</p>
          <div className="card__actions">
            <Link className="button button--primary" to="/actividades">
              Ver actividades
            </Link>
          </div>
        </section>
      )}

      {inscripciones?.map((inscripcion) => (
        <article key={inscripcion.id} className="card">
          <div className="item-header">
            <div>
              <h2>{nombreCompleto(inscripcion)}</h2>
              <p className="muted">
                Semestre {inscripcion.periodo} · Solicitada el {formatDateTime(inscripcion.solicitadaEn)}
              </p>
            </div>
            <EstadoBadge estado={inscripcion.estado} />
          </div>

          <CitaDetalle inscripcion={inscripcion} />

          {inscripcion.asistencia && (
            <>
              {inscripcion.estado === 'ACEPTADO' && (
                <HorarioTexto
                  horarios={datos?.horarios.get(inscripcion.actividadId) ?? []}
                  modalidadId={inscripcion.modalidadId}
                />
              )}
              <p>
                Asistencias: <strong>{inscripcion.asistencia.asistencias}</strong> · Faltas:{' '}
                <strong>{inscripcion.asistencia.faltas}</strong>
                {inscripcion.asistencia.faltasSeguidas > 1 &&
                  ` (las últimas ${inscripcion.asistencia.faltasSeguidas}, seguidas)`}
              </p>
            </>
          )}
          {inscripcion.estado === 'BAJA_POR_FALTAS' && (
            <p className="muted">
              Te dieron de baja por faltas seguidas. Podrás volver a solicitar esta actividad el próximo semestre. Si
              crees que es un error, habla con el responsable.
            </p>
          )}
          {inscripcion.estado === 'NO_SE_PRESENTO' && (
            <p className="muted">
              La solicitud se cerró porque no te presentaste a la entrevista. Puedes volver a solicitar en{' '}
              <Link to="/actividades">Actividades</Link>.
            </p>
          )}

          {(inscripcion.estado === 'PENDIENTE' || inscripcion.estado === 'CITADO') && (
            <div className="card__actions">
              <button
                className="button button--small button--danger-outline"
                type="button"
                disabled={cancelandoId === inscripcion.id}
                onClick={() => void cancelar(inscripcion)}
              >
                {cancelandoId === inscripcion.id ? 'Cancelando…' : 'Cancelar solicitud'}
              </button>
            </div>
          )}
        </article>
      ))}

      <Toast notice={notice} onClose={() => setNotice(undefined)} />
    </div>
  )
}
