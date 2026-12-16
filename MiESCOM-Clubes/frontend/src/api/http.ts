const CONNECTION_ERROR = 'No se pudo conectar con el servidor. Intenta de nuevo.'
const STORAGE_KEY = 'miescom.clubes.sesion'

// Prefijo de cada servicio. En desarrollo los resuelve el proxy de Vite (vite.config.ts).
/** Servicio de clubes: actividades, inscripciones y cuentas de gestión. */
export const CLUBES_API = '/clubes-api/api'
/** Servicio MiESCOM: cuentas de los alumnos. */
export const MIESCOM_API = '/miescom-api/api'

/** Error de la API con el mensaje que envía el servidor (campo "detail" de ProblemDetails). */
export class ApiError extends Error {
  readonly status: number
  /** Campo del formulario al que se refiere el error, si el servidor lo indica. */
  readonly field?: string

  constructor(status: number, message: string, field?: string) {
    super(message)
    this.status = status
    this.field = field
  }
}

// ---------- Token JWT ----------
// El del alumno lo emite MiESCOM y el de gestión, el servicio de clubes; se guarda de cuál es.
// Va en sessionStorage: sobrevive a recargar la página, pero se borra al cerrar la pestaña
// (útil en computadoras compartidas).

export type TipoSesion = 'alumno' | 'gestion'
type StoredToken = { tipo: TipoSesion; token: string }

export function getToken(): StoredToken | null {
  try {
    const stored = sessionStorage.getItem(STORAGE_KEY)
    return stored ? (JSON.parse(stored) as StoredToken) : null
  } catch {
    return null
  }
}

export function setToken(value: StoredToken | null) {
  try {
    if (value) {
      sessionStorage.setItem(STORAGE_KEY, JSON.stringify(value))
    } else {
      sessionStorage.removeItem(STORAGE_KEY)
    }
  } catch {
    // Sin acceso al almacenamiento (modo privado estricto): la sesión dura mientras no se recargue.
  }
}

// ---------- Peticiones ----------

/** Petición con el token en el encabezado Authorization: Bearer. Si el servidor responde 401, lo borra. */
export async function authFetch(url: string, init: RequestInit = {}): Promise<Response> {
  const headers = new Headers(init.headers)
  const stored = getToken()
  if (stored) {
    headers.set('Authorization', `Bearer ${stored.token}`)
  }

  const response = await fetch(url, { ...init, headers })
  if (response.status === 401) {
    setToken(null)
  }
  return response
}

let onSessionLost: (() => void) | undefined

/** Registra qué hacer cuando el servidor deja de aceptar el token a media sesión. */
export function setSessionLostHandler(handler: (() => void) | undefined) {
  onSessionLost = handler
}

/** Petición de una página con sesión: lanza ApiError si falla y avisa si la sesión ya no vale. */
export async function request(url: string, init?: RequestInit): Promise<Response> {
  const response = await authFetch(url, init)
  if (response.status === 401) {
    onSessionLost?.()
  }
  if (!response.ok) {
    throw await toApiError(response)
  }
  return response
}

export function jsonBody(body: unknown): RequestInit {
  return {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  }
}

// ---------- Errores ----------

// Respuestas cuyo mensaje escribe la aplicación para el usuario. En los demás errores 5xx
// el mensaje puede traer detalles internos (por ejemplo, de la base de datos), así que
// nunca se muestra.
function isUserFacing(status: number) {
  return status < 500 || status === 503
}

export async function toApiError(response: Response): Promise<ApiError> {
  if (isUserFacing(response.status)) {
    try {
      const body: { detail?: string; campo?: string } = await response.json()
      if (body.detail) {
        return new ApiError(response.status, body.detail, body.campo)
      }
    } catch {
      // La respuesta no es JSON (por ejemplo, el servidor no está corriendo).
    }
  }
  return new ApiError(response.status, CONNECTION_ERROR)
}

/** True si la acción no se hizo porque los datos en pantalla ya no están al día (409). */
export function isConflict(cause: unknown): boolean {
  return cause instanceof ApiError && cause.status === 409
}

/** Mensaje para mostrar en pantalla ante cualquier error de una llamada a la API. */
export function errorMessage(cause: unknown): string {
  return cause instanceof ApiError ? cause.message : CONNECTION_ERROR
}
