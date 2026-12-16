# MiESCOM · Actividades

Servicio de clubes y talleres de la ESCOM. Es un proyecto aparte de MiESCOM, con su propia base de datos, API y frontend. Los datos y las cuentas de los alumnos siguen en MiESCOM y se consultan por su API.

| | Dirección en desarrollo |
|---|---|
| Alumnos | `http://localhost:5174` |
| Responsables (presidente, profesor o PAE) y administración | `http://localhost:5174/gestion` |
| Vista por rol | `http://localhost:5174/vista-previa` |
| API (Swagger) | `http://localhost:5081` |
| MySQL (`miescom_clubes`) | puerto `3307` |

## Cómo arrancarlo

Desde la raíz del repositorio:

```powershell
.\MiESCOM-Clubes\scripts\iniciar.ps1
```

Arranca MiESCOM (si no está corriendo), la base de datos, la API y el frontend de clubes, y abre la vista por rol.

| Comando | Qué hace |
|---|---|
| `iniciar.ps1` | Arranca todo. Si clubes ya estaba abierto, lo reinicia |
| `iniciar.ps1 -ReiniciarBD` | Borra y vuelve a crear solo la base de clubes |
| `iniciar.ps1 -SinNavegador` | No abre el navegador |
| `detener.ps1` | Detiene clubes y MiESCOM |
| `detener.ps1 -Docker` | También detiene las bases de datos y Mailpit; los datos se conservan |

**Con `REINICIAR_BD=true` en `.env`, la base de MiESCOM se crea de cero cada vez que MiESCOM arranca.** La de clubes se conserva.

## Configuración

Todo va en un solo archivo, el `.env` de la raíz del repositorio. La plantilla es `.env.example`.

| Clave | Para qué | Si está vacía |
|---|---|---|
| `CLUBES_MYSQL_PASSWORD`, `CLUBES_MYSQL_ROOT_PASSWORD` | Contraseñas de la base de clubes | Se generan solas |
| `CLUBES_DATOS_EJEMPLO` | `true` o `false`: alumnos inventados en Fútbol y Música, para la vista por rol | Se crean |
| `CLUBES_MYSQL_PORT`, `CLUBES_BACKEND_PUERTO`, `CLUBES_FRONTEND_PUERTO` | Puertos | 3307, 5081 y 5174 |
| `JWT_KEY`, `INTEGRACION_CLIENT_ID`, `INTEGRACION_CLIENT_SECRET` | Las comparten los dos servicios: la sesión del alumno y la consulta de sus datos | Se generan solas |
| `EMAIL_PROVEEDOR`, `MSMAIL_*` | Correo, el mismo de MiESCOM | Mailpit |

Si tenías un `.env` en `MiESCOM-Clubes/`, la primera vez sus valores se copian al de la raíz. Después puedes borrarlo.

**Correo:** usa la misma API que MiESCOM (MSMail). Para cambiar entre MSMail y Mailpit, corre `.\scripts\correo.ps1` y después `iniciar.ps1` de clubes. Con Mailpit, los correos se ven en `http://localhost:8025` y no salen de tu computadora.

## Vista por rol

`/vista-previa` muestra qué puede hacer cada rol y permite entrar como presidente, PAE, profesor o administración sin escribir la contraseña. Dentro de la gestión, la barra «Viendo como» cambia de rol.

Solo existe en desarrollo: la página publicada no la incluye.

## Cuentas

- **Alumnos:** la misma cuenta de MiESCOM. También pueden registrarse desde aquí.
- **Gestión:** cuentas de este servicio. En desarrollo se crean cinco de prueba, con la contraseña `ClubesDemo2026!`:
  - `presidente.futbol@escom.example.edu`
  - `presidente.voleibol@escom.example.edu`
  - `profesor.musica@escom.example.edu`
  - `pae.futbol@escom.example.edu`
  - `admin.clubes@escom.example.edu`

## Qué hace

- **Alumno:** ve el catálogo con sus horarios, solicita su inscripción, consulta sus citas, cancela y, ya aceptado, ve sus asistencias y faltas.
- **Responsable** (presidente, profesor o PAE, con los mismos permisos en su actividad):
  - ve la boleta y el nombre de los aspirantes, los cita a entrevista (les llega un correo) y los acepta;
  - registra el horario semanal;
  - pasa lista durante la semana, o indica que no hubo sesión;
  - confirma la baja de quien llega a 5 faltas seguidas.
- **Administración:** lo mismo en todas las actividades. Además registra los semestres y los días sin clases, corrige listas de semanas anteriores y reincorpora a quien se dio de baja por error.

## Reglas que valida la API

**Solicitudes**

| Acción | Reglas |
|---|---|
| Solicitar | Dentro de las fechas del semestre; la actividad está activa; la modalidad es de esa actividad; una sola solicitud vigente por alumno, semestre, actividad y modalidad. No hay máximo de actividades |
| Citar | Fecha futura, a menos de un año y con zona horaria; lugar de hasta 200 caracteres y mensaje de hasta 500 |
| Aceptar | En los clubes, solo después de citar. En los talleres se puede aceptar directo mientras se define si llevan entrevista |
| Cancelar | Solo el propio alumno y antes de ser aceptado |
| No presentarse a la entrevista | Si pasan 3 días desde la cita y nadie lo aceptó, la solicitud se cierra sola. El alumno puede volver a solicitar, y el responsable puede darle otra cita o aceptarlo. El plazo está en `Citas:DiasParaAceptar` |

**Asistencia**

| Acción | Reglas |
|---|---|
| Agregar horario | No se cruza con otro de la misma actividad, salvo que sean de modalidades distintas. Cuenta desde el día en que se registra |
| Quitar horario | Las listas que ya se guardaron se conservan |
| Pasar lista | Solo en los días del horario y hasta hoy. Aparecen los aceptados que ya lo estaban ese día. El responsable la guarda o corrige hasta el domingo de esa semana |
| Cierre semanal | Desde el lunes, las listas sin guardar de la semana anterior se cierran solas, **con falta para todos**. Después solo las corrige la administración, hasta que termine el semestre |
| No hubo sesión | El responsable lo marca en esa fecha y nadie recibe falta |
| Días sin clases | Los registra la administración: hasta 60 días por registro, sin encimarse. No se pasa lista ni hay faltas. Si se registran tarde, se borran las faltas automáticas de esos días. No se quitan cuando ya pasó esa semana |
| Baja por faltas | Con 5 faltas seguidas el sistema avisa, y la confirma el responsable o la administración. El alumno no puede volver a esa actividad hasta el próximo semestre, salvo que la administración lo reincorpore. El número está en `Asistencia:FaltasParaBaja` |

**Estatus del alumno:** está inscrito si MiESCOM ya tiene su registro del semestre en curso, que llega con el archivo Ultra. Se consulta al solicitar y una vez al día. Quien no está inscrito puede solicitar y ser aceptado; a gestión le aparece marcado en rojo.

**General**

| Acción | Reglas |
|---|---|
| Registrar un semestre | Solo la administración. Clave de 5 dígitos que no se repite; no se cruza con otro semestre |
| Citar, aceptar o cancelar al mismo tiempo | Gana el primero; el otro recibe un aviso (409) |
| Entrar a gestión | 5 intentos fallidos bloquean la cuenta 15 minutos; máximo 10 intentos por minuto desde una dirección |
| Sesión de gestión | Se cierra tras 15 minutos sin actividad, o si la cuenta se desactiva o cambia de rol o de club |

## Base de datos

| Tabla | Qué guarda |
|---|---|
| `actividad` | Clubes y talleres |
| `actividad_modalidad` | Modalidades de una actividad (fútbol rápido, fútbol asociación) |
| `periodo` | Semestres, con las fechas en que se puede solicitar |
| `alumno` | Boleta, `estatus` (1 inscrito, 0 no) y último periodo con registro en MiESCOM |
| `inscripcion` | Solicitudes, citas, aceptaciones y bajas de cada semestre. Del alumno solo guarda la boleta y el nombre |
| `horario` | Día, hora y lugar de cada actividad o modalidad |
| `dia_sin_clases` | Vacaciones, días festivos y suspensiones de todo el plantel |
| `sesion` | Cada lista cerrada: de qué horario, qué día, quién la pasó (vacío si la cerró el sistema) y si no hubo sesión |
| `asistencia` | Quién asistió y quién faltó en cada sesión |
| `usuario_gestion` | Cuentas de responsables y administración |

La base también rechaza por su cuenta las solicitudes repetidas y los estados, roles o tipos que no existen.

- **Migraciones:** en desarrollo se aplican solas al arrancar. Para crear una, desde `backend/MiESCOM.Clubes.Api`: `dotnet ef migrations add Nombre -o Data/Migrations` (la primera vez, `dotnet tool restore`).
- **Tareas automáticas** (`Tareas/`): cerrar citas vencidas, cerrar listas de la semana anterior y consultar el estatus. Corren al arrancar y cada 10 minutos.

## Frontend

Parte del diseño y la estructura del frontend de MiESCOM: React, Vite y React Router.

```
frontend/src/
├── api/            # http.ts (token y errores), session.ts (cuentas) y un archivo por tema
├── components/     # menú, encabezado, avisos y formularios
├── hooks/          # useDatos: carga y recarga los datos de una página
├── pages/          # una por pantalla
├── vistaPrevia.ts  # cuentas de la vista por rol
└── App.tsx         # rutas según la sesión
```

- **Agregar una pantalla:** crea la página en `pages/`, registra su ruta en `App.tsx` y, si va en el menú, agrégala en `components/AppLayout.tsx`. Las de gestión van en `/gestion/...`.
- **Llamadas a las API:** el navegador solo habla con Vite, que reenvía `/clubes-api` a este servicio y `/miescom-api` a MiESCOM. Cuando exista el API Gateway, se cambian los prefijos en `api/http.ts`.

## Pendiente

- **Antes de publicar:** MiESCOM todavía no recibe el semestre de cada alumno fuera de los datos de prueba. Hasta que se cargue el Ultra, todos aparecerán como no inscritos.
- **Egresados en clubes y talleres:** falta definir si participan y con qué cuenta.
- **Cuentas de responsables:** no hay pantalla para crearlas; solo existen las de prueba.
