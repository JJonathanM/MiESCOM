import { useState } from 'react'
import { Link, useLocation } from 'react-router'
import {
  getActividades,
  getMisInscripciones,
  nombreCompleto,
  solicitarInscripcion,
  type Actividad,
  type Categoria,
  type Inscripcion,
} from '../api/actividades'
import { errorMessage, isConflict } from '../api/http'
import { getPlazo, type Plazo } from '../api/periodos'
import { Alert, type Notice } from '../components/Alert'
import { EstadoBadge } from '../components/EstadoBadge'
import { FilterPills } from '../components/FilterPills'
import { HorarioTexto } from '../components/HorarioTexto'
import { PageHeader } from '../components/PageHeader'
import { Toast } from '../components/Toast'
import { useDatos } from '../hooks/useDatos'
import { formatFecha } from '../utils/fecha'

type Filtro = 'todas' | Categoria

const CATEGORIA_LABEL: Record<Categoria, string> = { deportiva: 'Deportiva', cultural: 'Cultural' }
const TIPO_LABEL: Record<Actividad['tipo'], string> = { CLUB: 'Club', TALLER: 'Taller' }

async function cargar(signal: AbortSignal) {
  const [actividades, inscripciones, plazo] = await Promise.all([
    getActividades(signal),
    getMisInscripciones(signal),
    getPlazo(signal),
  ])
  return { actividades, inscripciones, plazo }
}

function textoPlazo({ abierto, periodo, desde, hasta }: Plazo) {
  if (abierto && hasta) {
    return `Solicitudes abiertas para el semestre ${periodo} hasta el ${formatFecha(hasta)}.`
  }
  return desde
    ? `Las solicitudes están cerradas. Abren el ${formatFecha(desde)} para el semestre ${periodo}.`
    : 'Las solicitudes están cerradas por ahora.'
}

/** Sin acentos ni mayúsculas, para buscar "musica" y encontrar "Música". */
function normalizar(texto: string) {
  return texto.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase().trim()
}

/** Catálogo de actividades, donde el alumno solicita su inscripción. */
export function ActividadesPage() {
  const { datos, setDatos, error, cargando, recargar } = useDatos(cargar)
  const [filtro, setFiltro] = useState<Filtro>('todas')
  const [busqueda, setBusqueda] = useState('')
  const [notice, setNotice] = useState<Notice>()
  // Aviso que deja otra página al redirigir aquí; por ejemplo, tras cambiar la contraseña.
  const avisoPrevio = (useLocation().state as { notice?: Notice } | null)?.notice

  const actividades = datos?.actividades ?? []
  // Si no se presentó a la entrevista, puede volver a solicitar.
  const inscripciones = (datos?.inscripciones ?? []).filter((i) => i.estado !== 'NO_SE_PRESENTO')
  const contar = (categoria: Categoria) => actividades.filter((a) => a.categoria === categoria).length
  const termino = normalizar(busqueda)
  const visibles = actividades.filter(
    (a) =>
      (filtro === 'todas' || a.categoria === filtro) &&
      normalizar([a.nombre, a.descripcion, ...a.modalidades.map((m) => m.nombre)].join(' ')).includes(termino),
  )

  async function solicitar(actividadId: number, modalidadId?: number) {
    setNotice(undefined)
    try {
      const creada = await solicitarInscripcion(actividadId, modalidadId)
      setDatos((prev) => prev && { ...prev, inscripciones: [creada, ...prev.inscripciones] })
      setNotice({ tone: 'success', message: `Enviamos tu solicitud para ${nombreCompleto(creada)}.` })
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
      if (isConflict(cause)) {
        recargar()
      }
    }
  }

  return (
    <div className="page">
      <PageHeader
        title="Actividades"
        text="Consulta la oferta del plantel y solicita tu inscripción."
        cargando={cargando}
        onRecargar={recargar}
      />

      {avisoPrevio && <Alert notice={avisoPrevio} />}
      {error && <Alert notice={{ tone: 'error', message: error }} />}
      {!datos && cargando && <p className="muted">Cargando actividades…</p>}

      {datos && (
        <>
          <p className={datos.plazo.abierto ? 'muted' : 'alert alert--info'}>{textoPlazo(datos.plazo)}</p>
          <div className="toolbar">
            <FilterPills
              label="Filtrar por categoría"
              options={[
                { id: 'todas', label: 'Todas', total: actividades.length },
                { id: 'deportiva', label: 'Deportivas', total: contar('deportiva') },
                { id: 'cultural', label: 'Culturales', total: contar('cultural') },
              ]}
              value={filtro}
              onChange={setFiltro}
            />
            <div className="toolbar__search">
              <label className="sr-only" htmlFor="buscar">
                Buscar actividad
              </label>
              <input
                id="buscar"
                type="search"
                placeholder="Buscar actividad"
                value={busqueda}
                onChange={(event) => setBusqueda(event.target.value)}
              />
            </div>
          </div>

          {visibles.length === 0 ? (
            <p className="card muted">No hay actividades con ese filtro.</p>
          ) : (
            <div className="activities-grid">
              {visibles.map((actividad) => (
                <ActividadCard
                  key={actividad.id}
                  actividad={actividad}
                  inscripciones={inscripciones.filter((i) => i.actividadId === actividad.id)}
                  abierto={datos.plazo.abierto}
                  onSolicitar={(modalidadId) => solicitar(actividad.id, modalidadId)}
                />
              ))}
            </div>
          )}
        </>
      )}

      <Toast notice={notice} onClose={() => setNotice(undefined)} />
    </div>
  )
}

type ActividadCardProps = {
  actividad: Actividad
  /** Solicitudes del alumno en esta actividad (una por modalidad, si tiene). */
  inscripciones: Inscripcion[]
  /** Si hoy se reciben solicitudes. */
  abierto: boolean
  onSolicitar: (modalidadId?: number) => Promise<void>
}

function ActividadCard({ actividad, inscripciones, abierto, onSolicitar }: ActividadCardProps) {
  const { modalidades } = actividad
  const [modalidadId, setModalidadId] = useState(modalidades[0]?.id)
  const [enviando, setEnviando] = useState(false)
  // La baja por faltas es de toda la actividad, en cualquier modalidad.
  const inscripcion =
    inscripciones.find((i) => i.estado === 'BAJA_POR_FALTAS') ??
    inscripciones.find((i) => (i.modalidadId ?? undefined) === modalidadId)

  async function handleSolicitar() {
    setEnviando(true)
    await onSolicitar(modalidadId)
    setEnviando(false)
  }

  return (
    <article className="card activity-card">
      <div className="item-header">
        <span className={`badge badge--${actividad.categoria}`}>
          {TIPO_LABEL[actividad.tipo]} · {CATEGORIA_LABEL[actividad.categoria]}
        </span>
        {inscripcion && <EstadoBadge estado={inscripcion.estado} />}
      </div>

      <h2>{actividad.nombre}</h2>
      <p className="muted">{actividad.descripcion}</p>

      {modalidades.length > 0 && (
        <fieldset className="modality-group">
          <legend className="sr-only">Modalidad de {actividad.nombre}</legend>
          {modalidades.map((modalidad) => (
            <label key={modalidad.id} className="modality-option">
              <input
                className="sr-only"
                type="radio"
                name={`modalidad-${actividad.id}`}
                checked={modalidad.id === modalidadId}
                onChange={() => setModalidadId(modalidad.id)}
              />
              {modalidad.nombre}
            </label>
          ))}
        </fieldset>
      )}

      <HorarioTexto horarios={actividad.horarios} modalidadId={modalidadId} />

      <div className="activity-card__actions">
        {inscripcion && (
          <Link className="button button--secondary button--small button--block" to="/mis-solicitudes">
            Ver mi solicitud
          </Link>
        )}
        {!inscripcion && abierto && (
          <button
            className="button button--primary button--small button--block"
            type="button"
            disabled={enviando}
            onClick={() => void handleSolicitar()}
          >
            {enviando ? 'Enviando…' : 'Solicitar inscripción'}
          </button>
        )}
      </div>
    </article>
  )
}
