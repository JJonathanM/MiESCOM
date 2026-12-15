# MiESCOM · Gestión de Clubes y Actividades

Microservicio independiente para la gestión de actividades culturales y deportivas de la ESCOM. Cuenta con su propia base de datos MySQL (`miescom_clubes`), backend en .NET 10 (`http://localhost:5081`) y frontend en React/Vite (`http://localhost:5174`).

## Cómo arrancarlo junto con MiESCOM

1. Arranca primero `MiESCOM` (`http://localhost:5173`, API `5080`, MySQL `3306`, Mailpit `8025`).
2. En esta carpeta ejecuta:

```powershell
.\scripts\iniciar.ps1
```

## Cuentas de prueba (desarrollo)

Contraseña de todas las cuentas demo: `ClubesDemo2026!`

- **Presidente de Fútbol:** `presidente.futbol@escom.example.edu`
- **Presidente de Voleibol:** `presidente.voleibol@escom.example.edu`
- **Administración (todas las actividades):** `admin.clubes@escom.example.edu`

## Flujo de conexión

- El alumno solicita o cancela su inscripción desde `MiESCOM` (`/actividades`), usando su mismo JWT.
- `MiESCOM.Clubes.Api` consulta `GET /api/integraciones/{boleta}` en `MiESCOM.Api` (sin tocar la base de datos principal) para obtener el nombre completo y el correo del alumno.
- El presidente de club solo ve **boleta y nombre** del aspirante, puede **citar a entrevista** (enviando correo de prueba a Mailpit) y **aceptar el ingreso**.
- Cuando el API Gateway esté disponible, basta con apuntar `MIESCOM_API_URL` y `CLUBES_API_URL` hacia la URL del Gateway.
