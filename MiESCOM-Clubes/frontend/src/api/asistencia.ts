import type { Horario, ResumenAsistencia } from './actividades'
import { CLUBES_API, jsonBody, request } from './http'

// ---------- Horario semanal ----------

export type NuevoHorario = {
  actividadId: number
  /** Null si es para toda la actividad. */
  modalidadId: number | null
  /** 1 = lunes … 7 = domingo. */
  dias: number[]
  /** "14:00" */
  horaInicio: string
  horaFin: string
  lugar: string
}

export type HorariosActividad = {
  /** Null si la administración todavía no registra el semestre. */
  periodo: string | null
  horarios: Horario[]
}

export async function getHorarios(actividadId: number, signal?: AbortSignal): Promise<HorariosActividad> {
  return (await request(`${CLUBES_API}/gestion/horarios?actividadId=${actividadId}`, { signal })).json()
}

export async function agregarHorario(horario: NuevoHorario): Promise<HorariosActividad> {
  return (await request(`${CLUBES_API}/gestion/horarios`, jsonBody(horario))).json()
}

export async function quitarHorario(id: number): Promise<void> {
  await request(`${CLUBES_API}/gestion/horarios/${id}`, { method: 'DELETE' })
}

// ---------- Pase de lista ----------

/** AUTOMATICA: nadie la guardó a tiempo y el sistema la cerró con falta para todos. */
export type EstadoSesion = 'PENDIENTE' | 'GUARDADA' | 'SUSPENDIDA' | 'AUTOMATICA'

export type Sesion = {
  horarioId: number
  /** "2027-01-12" */
  fecha: string
  horaInicio: string
  horaFin: string
  lugar: string
  modalidadNombre: string | null
  integrantes: number
  /** Null si todavía no se pasa lista o si no hubo sesión. */
  presentes: number | null
  estado: EstadoSesion
  /** Domingo de esa semana: último día del responsable para guardarla o corregirla. */
  limite: string
  /** Si la cuenta todavía puede guardarla o corregirla. */
  puedeEditar: boolean
}

export type Lista = {
  sesion: Sesion
  alumnos: { inscripcionId: number; boleta: string; nombreAlumno: string; presente: boolean }[]
}

export type Integrante = {
  inscripcionId: number
  boleta: string
  nombreAlumno: string
  modalidadNombre: string | null
  /** Null si todavía no se consulta a MiESCOM. */
  inscrito: boolean | null
  resumen: ResumenAsistencia
}

export type Integrantes = {
  /** Faltas seguidas a partir de las cuales se puede dar de baja. */
  faltasParaBaja: number
  integrantes: Integrante[]
}

const rutaLista = ({ horarioId, fecha }: Pick<Sesion, 'horarioId' | 'fecha'>) =>
  `${CLUBES_API}/gestion/sesiones/${horarioId}/${fecha}`

/** Sesiones del semestre hasta hoy, con y sin lista, de la más reciente a la más antigua. */
export async function getSesiones(actividadId: number, signal?: AbortSignal): Promise<Sesion[]> {
  return (await request(`${CLUBES_API}/gestion/sesiones?actividadId=${actividadId}`, { signal })).json()
}

export async function getLista(sesion: Sesion, signal?: AbortSignal): Promise<Lista> {
  return (await request(rutaLista(sesion), { signal })).json()
}

/** Guarda quiénes asistieron; el servidor les pone falta a los demás. */
export async function guardarLista(sesion: Sesion, presentes: number[]): Promise<Sesion> {
  return (await request(rutaLista(sesion), { ...jsonBody({ presentes }), method: 'PUT' })).json()
}

/** Registra que ese día no hubo sesión: no cuenta asistencias ni faltas. */
export async function marcarSinSesion(sesion: Sesion): Promise<Sesion> {
  return (await request(rutaLista(sesion), { ...jsonBody({ suspendida: true }), method: 'PUT' })).json()
}

export async function getIntegrantes(actividadId: number, signal?: AbortSignal): Promise<Integrantes> {
  return (await request(`${CLUBES_API}/gestion/integrantes?actividadId=${actividadId}`, { signal })).json()
}
