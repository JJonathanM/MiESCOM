import type { EstadoInscripcion } from '../api/actividades'

const ESTADOS: Record<EstadoInscripcion, { label: string; className: string }> = {
  PENDIENTE: { label: 'Pendiente', className: 'badge--pendiente' },
  CITADO: { label: 'Citado a entrevista', className: 'badge--citado' },
  ACEPTADO: { label: 'Aceptado', className: 'badge--aceptado' },
  CANCELADA: { label: 'Cancelada', className: 'badge--cancelada' },
  NO_SE_PRESENTO: { label: 'No se presentó', className: 'badge--rojo' },
  BAJA_POR_FALTAS: { label: 'Baja por faltas', className: 'badge--rojo' },
}

export function EstadoBadge({ estado }: { estado: EstadoInscripcion }) {
  const { label, className } = ESTADOS[estado]
  return <span className={`badge ${className}`}>{label}</span>
}
