const TOKEN_KEY = 'miescom.clubes.token'
const CONNECTION_ERROR = 'No se pudo conectar con el servidor de clubes.'

export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

export type GestionSession = {
  id: number
  correo: string
  nombre: string
  rol: 'PRESIDENTE' | 'ADMIN'
  actividadId: number | null
  actividadNombre: string | null
  token: string
}

export type ActividadGestion = {
  id: number
  slug: string
  nombre: string
  categoria: string
  tipo: string
}

export type EstadoInscripcion = 'PENDIENTE' | 'CITADO' | 'ACEPTADO' | 'CANCELADA'

export type GestionInscripcion = {
  id: number
  actividadId: number
  actividadSlug: string
  actividadNombre: string
  modalidadId: number | null
  modalidadNombre: string | null
  boleta: string
  nombreAlumno: string
  estado: EstadoInscripcion
  solicitadaEn: string
  citaFechaHora: string | null
  citaLugar: string | null
  citaMensaje: string | null
  aceptadaEn: string | null
}

export function getToken(): string | null {
  try {
    return sessionStorage.getItem(TOKEN_KEY)
  } catch {
    return null
  }
}

export function setToken(token: string | null) {
  try {
    if (token) {
      sessionStorage.setItem(TOKEN_KEY, token)
    } else {
      sessionStorage.removeItem(TOKEN_KEY)
    }
  } catch {
    // Sin acceso a almacenamiento.
  }
}

async function authFetch(url: string, init: RequestInit = {}): Promise<Response> {
  const headers = new Headers(init.headers)
  const token = getToken()
  if (token) {
    headers.set('Authorization', `Bearer ${token}`)
  }
  const response = await fetch(url, { ...init, headers })
  if (response.status === 401) {
    setToken(null)
  }
  return response
}

async function toApiError(response: Response): Promise<ApiError> {
  try {
    const body: { detail?: string } = await response.json()
    if (body.detail) {
      return new ApiError(response.status, body.detail)
    }
  } catch {
    // Respuesta sin JSON.
  }
  return new ApiError(response.status, CONNECTION_ERROR)
}

export function errorMessage(cause: unknown): string {
  return cause instanceof ApiError ? cause.message : CONNECTION_ERROR
}

export async function loginGestion(correo: string, password: string): Promise<GestionSession> {
  const response = await fetch('/api/gestion/auth/login', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ correo, password }),
  })

  if (response.status === 401) {
    throw new ApiError(401, 'Correo o contraseña incorrectos.')
  }
  if (!response.ok) {
    throw await toApiError(response)
  }

  const session: GestionSession = await response.json()
  setToken(session.token)
  return session
}

export async function getGestionSession(signal?: AbortSignal): Promise<GestionSession | null> {
  if (!getToken()) {
    return null
  }
  const response = await authFetch('/api/gestion/auth/me', { signal })
  if (response.status === 401) {
    return null
  }
  if (!response.ok) {
    throw await toApiError(response)
  }
  const session: GestionSession = await response.json()
  setToken(session.token)
  return session
}

export function logoutGestion() {
  setToken(null)
}

export async function getActividadesGestion(signal?: AbortSignal): Promise<ActividadGestion[]> {
  const response = await authFetch('/api/gestion/actividades', { signal })
  if (!response.ok) {
    throw await toApiError(response)
  }
  return response.json()
}

export async function getInscripcionesGestion(
  params: { actividadId?: number; estado?: string } = {},
  signal?: AbortSignal,
): Promise<GestionInscripcion[]> {
  const search = new URLSearchParams()
  if (params.actividadId) {
    search.set('actividadId', String(params.actividadId))
  }
  if (params.estado) {
    search.set('estado', params.estado)
  }
  const query = search.toString()
  const response = await authFetch(`/api/gestion/inscripciones${query ? `?${query}` : ''}`, { signal })
  if (!response.ok) {
    throw await toApiError(response)
  }
  return response.json()
}

export async function citarEntrevista(
  inscripcionId: number,
  payload: { fechaHora: string; lugar: string; mensaje: string },
): Promise<{ inscripcion: GestionInscripcion; correoEnviado: boolean }> {
  const response = await authFetch(`/api/gestion/inscripciones/${inscripcionId}/citar`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload),
  })
  if (!response.ok) {
    throw await toApiError(response)
  }
  return response.json()
}

export async function aceptarInscripcion(inscripcionId: number): Promise<GestionInscripcion> {
  const response = await authFetch(`/api/gestion/inscripciones/${inscripcionId}/aceptar`, {
    method: 'POST',
  })
  if (!response.ok) {
    throw await toApiError(response)
  }
  return response.json()
}
