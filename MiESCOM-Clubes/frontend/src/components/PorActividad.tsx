import { useState, type ReactNode } from 'react'
import { getActividades, type Actividad } from '../api/actividades'
import { getActividadesGestion } from '../api/solicitudes'
import { useDatos } from '../hooks/useDatos'
import { Alert } from './Alert'
import { PageHeader } from './PageHeader'

/** Actividades que administra la cuenta, con sus modalidades. */
async function cargar(signal: AbortSignal): Promise<Actividad[]> {
  const [mias, catalogo] = await Promise.all([getActividadesGestion(signal), getActividades(signal)])
  const ids = new Set(mias.map((a) => a.id))
  return catalogo.filter((a) => ids.has(a.id))
}

type PorActividadProps = {
  title: string
  text: string
  children: (actividad: Actividad) => ReactNode
}

/**
 * Página de gestión que trabaja con una actividad a la vez: el responsable entra directo a la suya
 * y la administración elige una. "Actualizar" vuelve a montar el contenido, que consulta sus datos.
 */
export function PorActividad({ title, text, children }: PorActividadProps) {
  const { datos: actividades, error, cargando, recargar } = useDatos(cargar)
  const [elegidaId, setElegidaId] = useState('')
  const [version, setVersion] = useState(0)

  const actividad =
    actividades?.length === 1 ? actividades[0] : actividades?.find((a) => String(a.id) === elegidaId)

  return (
    <div className="page">
      <PageHeader
        title={title}
        text={actividad ? `${actividad.nombre}. ${text}` : text}
        cargando={cargando}
        onRecargar={() => {
          recargar()
          setVersion((n) => n + 1)
        }}
      />

      {error && <Alert notice={{ tone: 'error', message: error }} />}
      {!actividades && cargando && <p className="muted">Cargando…</p>}

      {actividades && actividades.length > 1 && (
        <div className="toolbar__search">
          <label htmlFor="actividad">Actividad</label>
          <select id="actividad" value={elegidaId} onChange={(event) => setElegidaId(event.target.value)}>
            <option value="">Elige una actividad</option>
            {actividades.map((a) => (
              <option key={a.id} value={a.id}>
                {a.nombre}
              </option>
            ))}
          </select>
        </div>
      )}

      {actividad && <div key={`${actividad.id}-${version}`} className="page">{children(actividad)}</div>}
    </div>
  )
}
