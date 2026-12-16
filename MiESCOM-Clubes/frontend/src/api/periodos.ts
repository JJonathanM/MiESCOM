import { CLUBES_API, jsonBody, request } from './http'

/** Cuándo se puede solicitar. Si está cerrado, las fechas son las del siguiente plazo conocido. */
export type Plazo = {
  abierto: boolean
  periodo: string | null
  desde: string | null
  hasta: string | null
}

export async function getPlazo(signal?: AbortSignal): Promise<Plazo> {
  return (await request(`${CLUBES_API}/solicitudes/plazo`, { signal })).json()
}

/** Fechas en formato "2027-01-12". */
export type DatosPeriodo = {
  clave: string
  inicio: string
  fin: string
  solicitudesDesde: string
  solicitudesHasta: string
}

export type Periodo = DatosPeriodo & {
  id: number
  enCurso: boolean
  solicitudesAbiertas: boolean
}

export async function getPeriodos(signal?: AbortSignal): Promise<Periodo[]> {
  return (await request(`${CLUBES_API}/gestion/periodos`, { signal })).json()
}

/** Registra un semestre o, si se indica su id, corrige uno existente. */
export async function guardarPeriodo(datos: DatosPeriodo, id?: number): Promise<Periodo> {
  const init = id === undefined ? jsonBody(datos) : { ...jsonBody(datos), method: 'PUT' }
  return (await request(`${CLUBES_API}/gestion/periodos${id === undefined ? '' : `/${id}`}`, init)).json()
}

// ---------- Días sin clases ----------

export type DiaSinClases = {
  id: number
  desde: string
  hasta: string
  motivo: string
  /** Los de semanas que ya pasaron se quedan: sus sesiones se cerrarían con falta para todos. */
  puedeQuitarse: boolean
}

/** Los del semestre en curso en adelante. */
export async function getDiasSinClases(signal?: AbortSignal): Promise<DiaSinClases[]> {
  return (await request(`${CLUBES_API}/gestion/dias-sin-clases`, { signal })).json()
}

/** @param dia Con "hasta" en null es un solo día. */
export async function agregarDiaSinClases(dia: {
  desde: string
  hasta: string | null
  motivo: string
}): Promise<DiaSinClases> {
  return (await request(`${CLUBES_API}/gestion/dias-sin-clases`, jsonBody(dia))).json()
}

export async function quitarDiaSinClases(id: number): Promise<void> {
  await request(`${CLUBES_API}/gestion/dias-sin-clases/${id}`, { method: 'DELETE' })
}
