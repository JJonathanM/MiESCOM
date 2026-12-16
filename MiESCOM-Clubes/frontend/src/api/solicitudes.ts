import type { Inscripcion } from './actividades'
import { CLUBES_API, jsonBody, request } from './http'

/** Solicitud como la ve gestión. Del alumno solo se conocen la boleta y el nombre. */
export type Solicitud = Inscripcion & {
  boleta: string
  nombreAlumno: string
  /** Si está inscrito en el semestre; null si todavía no se consulta a MiESCOM. */
  inscrito: boolean | null
  /** En los clubes primero hay que citar a entrevista. */
  puedeAceptar: boolean
  /** Si está citado: pasada esta fecha sin aceptarlo, se registra que no se presentó. */
  aceptarAntesDe: string | null
}

export type ActividadGestion = {
  id: number
  nombre: string
}

/** Actividades que administra la cuenta: la suya si es presidente, todas si es administración. */
export async function getActividadesGestion(signal?: AbortSignal): Promise<ActividadGestion[]> {
  return (await request(`${CLUBES_API}/gestion/actividades`, { signal })).json()
}

export async function getSolicitudes(signal?: AbortSignal): Promise<Solicitud[]> {
  return (await request(`${CLUBES_API}/gestion/inscripciones`, { signal })).json()
}

export type Cita = {
  /** Fecha y hora en UTC (ISO 8601). */
  fechaHora: string
  lugar: string
  mensaje: string
}

export async function citar(id: number, cita: Cita): Promise<{ inscripcion: Solicitud; correoEnviado: boolean }> {
  return (await request(`${CLUBES_API}/gestion/inscripciones/${id}/citar`, jsonBody(cita))).json()
}

export async function aceptar(id: number): Promise<Solicitud> {
  return (await request(`${CLUBES_API}/gestion/inscripciones/${id}/aceptar`, { method: 'POST' })).json()
}

/** Confirma la baja de quien llegó al límite de faltas seguidas. */
export async function darDeBaja(id: number): Promise<Solicitud> {
  return (await request(`${CLUBES_API}/gestion/inscripciones/${id}/baja`, { method: 'POST' })).json()
}

/** Deshace una baja por faltas. Solo la administración. */
export async function reincorporar(id: number): Promise<Solicitud> {
  return (await request(`${CLUBES_API}/gestion/inscripciones/${id}/reincorporar`, { method: 'POST' })).json()
}
