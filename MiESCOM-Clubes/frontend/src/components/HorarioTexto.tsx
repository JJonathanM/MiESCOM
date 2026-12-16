import type { Horario } from '../api/actividades'
import { DIAS, formatHoras } from '../utils/fecha'

const lista = new Intl.ListFormat('es-MX')

/** Junta los días que comparten hora y lugar: "Lunes y miércoles · 2:00 p.m. a 4:00 p.m. · Cancha 1". */
function agrupar(horarios: Horario[]) {
  const grupos = new Map<string, { horario: Horario; dias: string[] }>()
  for (const horario of horarios) {
    const clave = [horario.horaInicio, horario.horaFin, horario.lugar, horario.modalidadId].join('|')
    const grupo = grupos.get(clave)
    const dia = DIAS[horario.dia - 1]
    if (grupo) {
      grupo.dias.push(dia.toLowerCase())
    } else {
      grupos.set(clave, { horario, dias: [dia] })
    }
  }
  return [...grupos.values()]
}

type HorarioTextoProps = {
  horarios: Horario[]
  /** Muestra solo el de esta modalidad y el general. */
  modalidadId?: number | null
}

/** Horario de una actividad, para el alumno. No muestra nada si todavía no lo registran. */
export function HorarioTexto({ horarios, modalidadId }: HorarioTextoProps) {
  const grupos = agrupar(horarios.filter((h) => h.modalidadId === null || h.modalidadId === modalidadId))
  if (grupos.length === 0) {
    return null
  }
  return (
    <ul className="horario-texto" aria-label="Horario">
      {grupos.map(({ horario, dias }) => (
        <li key={horario.id}>
          {lista.format(dias)} · {formatHoras(horario.horaInicio, horario.horaFin)} · {horario.lugar}
        </li>
      ))}
    </ul>
  )
}
