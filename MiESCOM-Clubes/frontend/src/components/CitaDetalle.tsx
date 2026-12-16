import type { Inscripcion } from '../api/actividades'
import { formatDateTime } from '../utils/fecha'

/** Datos de la entrevista; no muestra nada si la solicitud no está citada. */
export function CitaDetalle({ inscripcion }: { inscripcion: Inscripcion }) {
  if (inscripcion.estado !== 'CITADO' || !inscripcion.citaFechaHora) {
    return null
  }
  return (
    <div className="alert alert--info">
      <p>
        <strong>Entrevista:</strong> {formatDateTime(inscripcion.citaFechaHora)} · {inscripcion.citaLugar}
      </p>
      {inscripcion.citaMensaje && <p>{inscripcion.citaMensaje}</p>}
    </div>
  )
}
