import { CLUBES_API, jsonBody, request } from './http'

export type Categoria = 'deportiva' | 'cultural'

export type Modalidad = {
  id: number
  slug: string
  nombre: string
}

export type Horario = {
  id: number
  /** Null si es para toda la actividad. */
  modalidadId: number | null
  modalidadNombre: string | null
  /** 1 = lunes … 7 = domingo. */
  dia: number
  /** "14:00:00" */
  horaInicio: string
  horaFin: string
  lugar: string
}

export type Actividad = {
  id: number
  slug: string
  nombre: string
  categoria: Categoria
  tipo: 'CLUB' | 'TALLER'
  descripcion: string
  modalidades: Modalidad[]
  horarios: Horario[]
}

export type EstadoInscripcion =
  | 'PENDIENTE'
  | 'CITADO'
  | 'ACEPTADO'
  | 'CANCELADA'
  | 'NO_SE_PRESENTO'
  | 'BAJA_POR_FALTAS'

export type ResumenAsistencia = {
  asistencias: number
  faltas: number
  /** Desde la última vez que asistió. */
  faltasSeguidas: number
}

export type Inscripcion = {
  id: number
  /** Semestre, por ejemplo "20271". */
  periodo: string
  actividadId: number
  actividadNombre: string
  modalidadId: number | null
  modalidadNombre: string | null
  estado: EstadoInscripcion
  solicitadaEn: string
  citaFechaHora: string | null
  citaLugar: string | null
  citaMensaje: string | null
  aceptadaEn: string | null
}

/** Solicitud del alumno. La asistencia solo viene si fue aceptado, aunque después lo hayan dado de baja. */
export type MiInscripcion = Inscripcion & { asistencia: ResumenAsistencia | null }

/** "Fútbol (Fútbol rápido)" o solo "Ajedrez" si la actividad no tiene modalidades. */
export function nombreCompleto({ actividadNombre, modalidadNombre }: Pick<Inscripcion, 'actividadNombre' | 'modalidadNombre'>) {
  return modalidadNombre ? `${actividadNombre} (${modalidadNombre})` : actividadNombre
}

export async function getActividades(signal?: AbortSignal): Promise<Actividad[]> {
  return (await request(`${CLUBES_API}/actividades`, { signal })).json()
}

/** Solicitudes del alumno en el semestre; las canceladas no vienen. */
export async function getMisInscripciones(signal?: AbortSignal): Promise<MiInscripcion[]> {
  return (await request(`${CLUBES_API}/inscripciones/mias`, { signal })).json()
}

export async function solicitarInscripcion(actividadId: number, modalidadId?: number): Promise<MiInscripcion> {
  return (await request(`${CLUBES_API}/inscripciones`, jsonBody({ actividadId, modalidadId }))).json()
}

export async function cancelarInscripcion(id: number): Promise<void> {
  await request(`${CLUBES_API}/inscripciones/${id}/cancelar`, { method: 'POST' })
}
