/** Cuenta de prueba de un rol, para ver sus pantallas sin escribir correo ni contraseña. */
export type CuentaDemo = {
  correo: string
  label: string
  /** Nombre del rol como se le explica a quien no conoce el proyecto. */
  rol: string
  puede: string[]
}

/**
 * Cuentas que crea el servicio de clubes en desarrollo (InicializadorBaseDeDatos.cs).
 * Es null en la página publicada, que no las incluye.
 */
export const VISTA_PREVIA: { password: string; cuentas: CuentaDemo[] } | null = import.meta.env.DEV
  ? {
      password: 'ClubesDemo2026!',
      cuentas: [
        {
          correo: 'presidente.futbol@escom.example.edu',
          label: 'Presidente de Fútbol',
          rol: 'Alumno líder de club',
          puede: [
            'Ve quién solicitó entrar a su club, lo cita a entrevista y lo acepta.',
            'Registra el horario y pasa lista durante la semana.',
            'Confirma la baja de quien lleva 5 faltas seguidas.',
          ],
        },
        {
          correo: 'pae.futbol@escom.example.edu',
          label: 'PAE de Fútbol',
          rol: 'PAE',
          puede: [
            'Tiene los mismos permisos que el presidente, en el mismo club.',
            'Los dos trabajan sobre las mismas solicitudes y listas.',
          ],
        },
        {
          correo: 'profesor.musica@escom.example.edu',
          label: 'Profesor de Música',
          rol: 'Profesor',
          puede: [
            'Hace lo mismo, pero en su taller.',
            'En los talleres puede aceptar sin entrevista.',
          ],
        },
        {
          correo: 'admin.clubes@escom.example.edu',
          label: 'Administración',
          rol: 'Administración',
          puede: [
            'Ve todas las actividades.',
            'Registra los semestres y los días sin clases.',
            'Corrige las listas de semanas anteriores y reincorpora a quien se dio de baja por error.',
          ],
        },
      ],
    }
  : null
