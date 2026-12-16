import {
  ApiError,
  authFetch,
  CLUBES_API,
  getToken,
  jsonBody,
  MIESCOM_API,
  setToken,
  toApiError,
} from './http'

export const BOLETA_LENGTH = 10
export const PASSWORD_MIN_LENGTH = 8
export const BOLETA_ERROR = `La boleta debe tener ${BOLETA_LENGTH} dígitos.`

/** Alumno con su cuenta de MiESCOM. */
export type AlumnoSession = {
  tipo: 'alumno'
  boleta: string
  nombre: string
  /** True mientras no cambie la contraseña temporal que recibió por correo. */
  mustChangePassword: boolean
  idleTimeoutMs: number
}

/** Responsable de una actividad o administración, con su cuenta del servicio de clubes. */
export type GestionSession = {
  tipo: 'gestion'
  nombre: string
  correo: string
  rol: 'PRESIDENTE' | 'PROFESOR' | 'PAE' | 'ADMIN'
  actividadNombre: string | null
  idleTimeoutMs: number
}

export type Session = AlumnoSession | GestionSession

type AlumnoResponse = {
  token: string
  boleta: string
  displayName: string
  mustChangePassword: boolean
  idleTimeoutSeconds: number
}

type GestionResponse = Omit<GestionSession, 'tipo' | 'idleTimeoutMs'> & { token: string; idleTimeoutSeconds: number }

async function startAlumno(response: Response): Promise<AlumnoSession> {
  const data: AlumnoResponse = await response.json()
  setToken({ tipo: 'alumno', token: data.token })
  return {
    tipo: 'alumno',
    boleta: data.boleta,
    nombre: data.displayName,
    mustChangePassword: data.mustChangePassword,
    idleTimeoutMs: data.idleTimeoutSeconds * 1000,
  }
}

async function startGestion(response: Response): Promise<GestionSession> {
  const { token, nombre, correo, rol, actividadNombre, idleTimeoutSeconds }: GestionResponse = await response.json()
  setToken({ tipo: 'gestion', token })
  return { tipo: 'gestion', nombre, correo, rol, actividadNombre, idleTimeoutMs: idleTimeoutSeconds * 1000 }
}

/**
 * Devuelve la sesión actual, o null si no hay token o ya venció.
 * Cada llamada con un token válido recibe uno nuevo, lo que renueva el plazo de inactividad.
 */
export async function getCurrentSession(signal?: AbortSignal): Promise<Session | null> {
  const stored = getToken()
  if (!stored) {
    return null
  }

  const esAlumno = stored.tipo === 'alumno'
  const url = esAlumno ? `${MIESCOM_API}/auth/me` : `${CLUBES_API}/gestion/auth/me`
  const response = await authFetch(url, { signal })
  if (response.status === 401) {
    return null
  }
  if (!response.ok) {
    throw await toApiError(response)
  }
  return esAlumno ? startAlumno(response) : startGestion(response)
}

/** Cierra la sesión en este navegador: borra el token. */
export function logout() {
  setToken(null)
}

// ---------- Alumnos (cuenta de MiESCOM) ----------

export async function loginAlumno(boleta: string, password: string): Promise<AlumnoSession> {
  const response = await fetch(`${MIESCOM_API}/auth/login`, jsonBody({ boleta, password }))
  if (response.status === 401) {
    throw new ApiError(401, 'Boleta o contraseña incorrectas.')
  }
  if (response.status === 400) {
    throw new ApiError(400, BOLETA_ERROR, 'boleta')
  }
  if (!response.ok) {
    // Cuenta bloqueada (423), demasiados intentos (429) o error del servidor.
    throw await toApiError(response)
  }
  return startAlumno(response)
}

/**
 * Crea la cuenta de un alumno inscrito y le envía una contraseña temporal por correo.
 * @returns El correo al que se envió, parcialmente oculto (a*****o@example.com).
 */
export async function registrarAlumno(boleta: string): Promise<string> {
  const response = await fetch(`${MIESCOM_API}/auth/registro`, jsonBody({ boleta }))
  if (response.status === 400) {
    throw new ApiError(400, BOLETA_ERROR, 'boleta')
  }
  if (!response.ok) {
    throw await toApiError(response)
  }
  const { correo }: { correo: string } = await response.json()
  return correo
}

/** Cambia la contraseña de MiESCOM. Los tokens de otros dispositivos dejan de valer; aquí se recibe uno nuevo. */
export async function cambiarPassword(passwordActual: string, passwordNueva: string): Promise<AlumnoSession> {
  const response = await authFetch(
    `${MIESCOM_API}/auth/cambiar-password`,
    jsonBody({ passwordActual, passwordNueva }),
  )
  if (!response.ok) {
    throw await toApiError(response)
  }
  return startAlumno(response)
}

// ---------- Gestión (cuenta del servicio de clubes) ----------

export async function loginGestion(correo: string, password: string): Promise<GestionSession> {
  const response = await fetch(`${CLUBES_API}/gestion/auth/login`, jsonBody({ correo, password }))
  if (response.status === 401) {
    throw new ApiError(401, 'Correo o contraseña incorrectos.')
  }
  if (!response.ok) {
    // Cuenta bloqueada (423), demasiados intentos (429) o error del servidor.
    throw await toApiError(response)
  }
  return startGestion(response)
}
