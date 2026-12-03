# MiESCOM

Página web para el registro de alumnos en actividades culturales y deportivas, con planes de sumar otros servicios más adelante.

> **Estado: prueba de concepto.** Funcionan el registro de usuario con contraseña temporal por correo, el inicio de sesión, el cambio de contraseña y la consulta de "Mi perfil" con datos de MySQL. En desarrollo se usan alumnos inventados.

## Requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) LTS
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (MySQL y Mailpit para desarrollo)

## Cómo ejecutarlo

Toda la configuración local va en un solo archivo, `.env`, que no se sube al repo: contraseñas, correo, datos de prueba y opciones de arranque. La plantilla con todas las opciones explicadas es `.env.example`.

**Con un solo comando (recomendado).** Desde la raíz del repo:

```powershell
.\scripts\iniciar.ps1
```

**La primera vez,** el script crea `.env` y lo abre para que pongas las contraseñas de MySQL; guárdalo y vuelve a correrlo. A partir de ahí:

1. Abre Docker Desktop si está cerrado y levanta MySQL y Mailpit.
2. Abre el backend (`http://localhost:5080`) y el frontend (`http://localhost:5173`), cada uno en su ventana.
3. Abre el navegador.

| Comando | Qué hace |
|---|---|
| `.\scripts\iniciar.ps1` | Arranca todo (si ya estaba corriendo, lo reinicia) |
| `.\scripts\iniciar.ps1 -ReiniciarBD` | Igual, pero borra la base de datos y la crea de cero |
| `.\scripts\correo.ps1 MSMail` / `.\scripts\correo.ps1 Mailpit` | Cambia entre correo real y Mailpit (reinicia el backend solo) |
| `.\scripts\detener.ps1` | Detiene el backend y el frontend (`-Docker` también detiene MySQL y Mailpit) |
| `.\scripts\reiniciar-registro.ps1` | Borra las cuentas para repetir el registro |

**A mano, sin los scripts:**

1. Configura `.env` y levanta los contenedores: `docker compose up -d`.
2. Guarda la cadena de conexión con `dotnet user-secrets set "ConnectionStrings:MiEscom" "server=127.0.0.1;port=3306;database=miescom;user=miescom;password=LA_DEL_ENV" --project backend/MiESCOM.Api`.
3. Corre `dotnet run --project backend/MiESCOM.Api`.
4. En otra terminal, corre `npm install` y `npm run dev` en `frontend`.

**Probar:** abre `http://localhost:5173`, elige **Registrarme** y escribe la boleta `2099630001`. El correo con la contraseña temporal aparece en Mailpit, `http://localhost:8025`. Al entrar con ella, la aplicación pide cambiarla.

| Boleta de prueba | Caso |
|---|---|
| `2099630001` | Correo institucional |
| `2099630002` | Solo correo personal |
| `2099630003` | Sin correo: el registro lo rechaza |

Todos los datos de prueba son inventados (boletas del año 2099 y correos de dominios reservados).

**Repetir el registro:** `.\scripts\reiniciar-registro.ps1` borra todas las cuentas y los correos de Mailpit; con una boleta (`.\scripts\reiniciar-registro.ps1 2099630001`) borra solo esa. Los alumnos de prueba se conservan y no hace falta reiniciar el backend.

## Correo

En desarrollo los correos van a Mailpit (`http://localhost:8025`) y no se envían a nadie. Para enviarlos de verdad con la API institucional MSMail de la ESCOM:

1. Pon en `.env` las credenciales que dio el profesor: `MSMAIL_ID`, `MSMAIL_NAME` y `MSMAIL_CODE`.
2. Cambia el proveedor: `.\scripts\correo.ps1 MSMail`. Para volver: `.\scripts\correo.ps1 Mailpit`.

Las credenciales nunca van en el repo.

## Datos de prueba

En desarrollo, los alumnos de prueba se cargan de un archivo CSV cada vez que arranca el backend:

- **Sin configurar nada:** `database/datos-prueba.csv`, con 3 alumnos inventados. Ese archivo también sirve de plantilla, porque la primera línea nombra las columnas.
- **Con datos reales** (por ejemplo, tu correo): copia ese archivo **fuera del repo** y pon su ruta en `DATOS_PRUEBA_ARCHIVO` en `.env`.
- **Columnas:** solo `boleta`, `primer_apellido` y `nombre` son obligatorias. Las demás cubren correos, CURP, teléfonos y la situación académica (periodo, programa, plan, turno, promedio, créditos, grupos…).
- **El archivo manda:** cada arranque actualiza los alumnos con lo que dice el archivo. Las cuentas de usuario no se tocan.

## API y autenticación

El login entrega un **token JWT** (15 minutos, se renueva con la actividad). Las peticiones autenticadas lo envían en `Authorization: Bearer <token>`.

| Método | Ruta | Autorización |
|---|---|---|
| POST | `/api/auth/registro`, `/api/auth/login` | Pública |
| GET | `/api/auth/me` | JWT de alumno (devuelve un token nuevo) |
| POST | `/api/auth/cambiar-password` | JWT de alumno |
| GET | `/api/alumnos/me`, `/api/alumnos/{boleta}` | JWT de alumno; solo sus propios datos (otra boleta → 403) |
| POST | `/api/auth/integracion/token` | Credenciales de integración (`Integracion:ClientId` y `Integracion:ClientSecret`, fuera del repo) |
| POST | `/api/integraciones/alumnos` | JWT de integración. Endpoint privado para los sistemas del profesor; el frontend no lo usa |

La llave para firmar los tokens va en `JWT_KEY` del `.env`; `iniciar.ps1` la genera la primera vez. Sin ella, el backend genera una al arrancar y hay que volver a iniciar sesión después de reiniciarlo.

## Estructura

```
docker-compose.yml                   # MySQL 8.4 y Mailpit, solo en 127.0.0.1
scripts/                             # iniciar, detener, correo y reiniciar-registro (desarrollo)
.env.example                         # Plantilla de la configuración local (.env, fuera del repo)
database/schema.sql                  # SQL del esquema, generado de la migración (solo para leerlo)
backend/MiESCOM.Api/
├── Program.cs                       # Configuración: base de datos, JWT, políticas, límites de intentos
├── Auth/                            # Login, registro, cambio de contraseña, tokens JWT
├── Alumnos/                         # GET del perfil (solo datos propios) y lectura de la CURP
├── Integraciones/                   # POST privado para sistemas externos
├── Data/                            # Tablas (Entity Framework Core), migraciones y datos de prueba
└── Email/                           # Envío de correos: API MSMail, SMTP (MailKit) o Mailpit
frontend/src/
├── App.tsx                          # Rutas y sesión
├── api/                             # Llamadas a la API
├── components/                      # Encabezado, menú lateral, formularios
└── pages/                           # Login, Registro, Inicio, Mi perfil, Cambiar contraseña
```

## Cambiar el esquema de la base de datos

1. Modifica las clases de `backend/MiESCOM.Api/Data/`.
2. Crea la migración: `dotnet tool restore` y luego `dotnet ef migrations add NombreDelCambio --project backend/MiESCOM.Api --output-dir Data/Migrations`.
3. Al reiniciar el backend en desarrollo, la migración se aplica sola.
4. Actualiza el SQL de referencia: `dotnet ef migrations script --project backend/MiESCOM.Api -o database/schema.sql`.

## Cómo trabajamos

- `main` siempre debe funcionar y no recibe pushes directos.
- Cada cambio va en una rama corta (`feat/...`, `fix/...`, `docs/...`) y entra por pull request con la revisión de la otra persona.
- Nunca subas secretos ni datos reales de alumnos. Los datos de prueba deben ser inventados.
