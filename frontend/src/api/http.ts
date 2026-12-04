const CONNECTION_ERROR = 'No se pudo conectar con el servidor. Intenta de nuevo.'
const TOKEN_KEY = 'miescom.token'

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
// Se guarda en sessionStorage: sobrevive a recargar la página, pero se borra al cerrar la
// pestaña (útil en computadoras compartidas). Dura 15 minutos y se renueva con la actividad.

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
    // Sin acceso al almacenamiento (modo privado estricto): la sesión dura mientras no se recargue.
  }
}

/** Petición con el token en el encabezado Authorization: Bearer. Si el servidor responde 401, lo borra. */
export async function authFetch(url: string, init: RequestInit = {}): Promise<Response> {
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

// ---------- Errores ----------

// Respuestas cuyo mensaje escribe la aplicación para el alumno. En los demás errores 5xx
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

/** Mensaje para mostrar en pantalla ante cualquier error de una llamada a la API. */
export function errorMessage(cause: unknown): string {
  return cause instanceof ApiError ? cause.message : CONNECTION_ERROR
}

export async function postJson(url: string, body: unknown, { auth = false } = {}): Promise<Response> {
  const init: RequestInit = {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  }
  return auth ? authFetch(url, init) : fetch(url, init)
}
