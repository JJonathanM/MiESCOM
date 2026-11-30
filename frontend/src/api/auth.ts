import { authFetch, getToken, postJson, setToken, toApiError } from './http'

export type User = {
  boleta: string
  displayName: string
}

export type AuthSession = {
  user: User
  /** True mientras el alumno no cambie la contraseña temporal que recibió por correo. */
  mustChangePassword: boolean
  /** Tiempo sin actividad tras el cual vence el token (15 minutos). */
  idleTimeoutMs: number
}

type SessionResponse = User & {
  token: string
  mustChangePassword: boolean
  idleTimeoutSeconds: number
}

export const BOLETA_LENGTH = 10
export const PASSWORD_MIN_LENGTH = 8

export class InvalidCredentialsError extends Error {}
export class InvalidBoletaError extends Error {}

/** Guarda el token JWT que entrega el servidor y devuelve los datos de la sesión. */
function startSession({ token, idleTimeoutSeconds, mustChangePassword, boleta, displayName }: SessionResponse): AuthSession {
  setToken(token)
  return { user: { boleta, displayName }, mustChangePassword, idleTimeoutMs: idleTimeoutSeconds * 1000 }
}

/**
 * Devuelve la sesión actual, o null si no hay token o ya venció.
 * Cada llamada con un token válido recibe uno nuevo, lo que renueva el plazo de inactividad.
 */
export async function getCurrentSession(signal?: AbortSignal): Promise<AuthSession | null> {
  if (!getToken()) {
    return null
  }

  const response = await authFetch('/api/auth/me', { signal })
  if (response.status === 401) {
    return null
  }
  if (!response.ok) {
    throw await toApiError(response)
  }
  return startSession(await response.json())
}

export async function login(boleta: string, password: string): Promise<AuthSession> {
  const response = await postJson('/api/auth/login', { boleta, password })

  if (response.status === 401) {
    throw new InvalidCredentialsError()
  }
  if (response.status === 400) {
    throw new InvalidBoletaError()
  }
  if (!response.ok) {
    // Cuenta bloqueada (423), demasiados intentos (429) o error del servidor.
    throw await toApiError(response)
  }
  return startSession(await response.json())
}

/** Cierra la sesión en este navegador: borra el token. */
export async function logout(): Promise<void> {
  setToken(null)
}

/**
 * Crea la cuenta de un alumno inscrito y le envía una contraseña temporal por correo.
 * @returns El correo al que se envió, parcialmente oculto (a*****o@example.com).
 */
export async function registrar(boleta: string): Promise<string> {
  const response = await postJson('/api/auth/registro', { boleta })

  if (response.status === 400) {
    throw new InvalidBoletaError()
  }
  if (!response.ok) {
    throw await toApiError(response)
  }
  const { correo }: { correo: string } = await response.json()
  return correo
}

/** Cambia la contraseña. Los tokens de otros dispositivos dejan de valer; aquí se recibe uno nuevo. */
export async function cambiarPassword(passwordActual: string, passwordNueva: string): Promise<AuthSession> {
  const response = await postJson('/api/auth/cambiar-password', { passwordActual, passwordNueva }, { auth: true })

  if (!response.ok) {
    throw await toApiError(response)
  }
  return startSession(await response.json())
}
