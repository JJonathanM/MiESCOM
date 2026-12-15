import { authFetch, toApiError } from './http'

export type CategoriaActividad = 'deportiva' | 'cultural'

export type ActividadModalidad = {
  id: number
  slug: string
  nombre: string
}

export type Actividad = {
  id: number
  slug: string
  nombre: string
  categoria: CategoriaActividad
  tipo: string
  descripcion: string
  modalidades: ActividadModalidad[]
}

export type EstadoInscripcion = 'PENDIENTE' | 'CITADO' | 'ACEPTADO' | 'CANCELADA'

export type InscripcionAlumno = {
  id: number
  actividadId: number
  actividadSlug: string
  actividadNombre: string
  modalidadId: number | null
  modalidadSlug: string | null
  modalidadNombre: string | null
  estado: EstadoInscripcion
  solicitadaEn: string
  citaFechaHora: string | null
  citaLugar: string | null
  citaMensaje: string | null
  aceptadaEn: string | null
}

const CLUBES_BASE = '/clubes-api'

export async function getActividades(signal?: AbortSignal): Promise<Actividad[]> {
  const response = await fetch(`${CLUBES_BASE}/api/actividades`, { signal })
  if (!response.ok) {
    throw await toApiError(response)
  }
  return response.json()
}

export async function getMisInscripciones(signal?: AbortSignal): Promise<InscripcionAlumno[]> {
  const response = await authFetch(`${CLUBES_BASE}/api/inscripciones/mias`, { signal })
  if (!response.ok) {
    throw await toApiError(response)
  }
  return response.json()
}

export async function solicitarInscripcion(payload: {
  actividadId: number
  modalidadId?: number
}): Promise<InscripcionAlumno> {
  const response = await authFetch(`${CLUBES_BASE}/api/inscripciones`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload),
  })
  if (!response.ok) {
    throw await toApiError(response)
  }
  return response.json()
}

export async function cancelarInscripcion(inscripcionId: number): Promise<void> {
  const response = await authFetch(`${CLUBES_BASE}/api/inscripciones/${inscripcionId}/cancelar`, {
    method: 'POST',
  })
  if (!response.ok) {
    throw await toApiError(response)
  }
}
