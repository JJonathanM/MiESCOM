const formato = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeStyle: 'short' })
const formatoDia = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium' })
const formatoDiaSemana = new Intl.DateTimeFormat('es-MX', { weekday: 'long', day: 'numeric', month: 'long' })
const formatoHora = new Intl.DateTimeFormat('es-MX', { timeStyle: 'short' })

/** 1 = lunes … 7 = domingo, igual que en la API. */
export const DIAS = ['Lunes', 'Martes', 'Miércoles', 'Jueves', 'Viernes', 'Sábado', 'Domingo']

/** "11 ene 2027, 1:00 p.m.", en la hora del navegador. */
export function formatDateTime(iso: string): string {
  return formato.format(new Date(iso))
}

// "2027-01-12" a secas sería medianoche UTC, que en México todavía es el día anterior.
const fechaLocal = (fecha: string) => new Date(`${fecha}T00:00:00`)

/** "2027-01-12" → "12 ene 2027" */
export function formatFecha(fecha: string): string {
  return formatoDia.format(fechaLocal(fecha))
}

/** "2027-01-12" → "Martes, 12 de enero" */
export function formatFechaLarga(fecha: string): string {
  const texto = formatoDiaSemana.format(fechaLocal(fecha))
  return texto[0].toUpperCase() + texto.slice(1)
}

/** "14:00:00" y "16:00:00" → "2:00 p.m. a 4:00 p.m." */
export function formatHoras(inicio: string, fin: string): string {
  const hora = (texto: string) => formatoHora.format(new Date(`2000-01-01T${texto}`))
  return `${hora(inicio)} a ${hora(fin)}`
}

/** Fecha en el formato de <input type="datetime-local">, en la hora del navegador. */
export function toDateTimeLocal(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0')
  const dia = `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
  return `${dia}T${pad(date.getHours())}:${pad(date.getMinutes())}`
}
