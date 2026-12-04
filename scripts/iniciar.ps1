<#
.SYNOPSIS
    Arranca MiESCOM con un solo comando, usando la configuración del archivo .env.

.DESCRIPTION
    1. Revisa el archivo .env (si no existe, lo crea desde .env.example y lo abre).
    2. Abre Docker Desktop si está cerrado y levanta MySQL y Mailpit.
    3. Si se pide, borra la base de datos para empezar de cero (REINICIAR_BD o -ReiniciarBD).
    4. Detiene un backend o frontend de esta carpeta que siguiera abierto.
    5. Abre el backend y el frontend, cada uno en su ventana (para ver sus mensajes).
    6. Espera a que respondan y abre el navegador.

.EXAMPLE
    .\scripts\iniciar.ps1
    Arranque normal.

.EXAMPLE
    .\scripts\iniciar.ps1 -ReiniciarBD
    Borra la base de datos (cuentas, alumnos y tablas) y la crea de nuevo con los datos de prueba.

.EXAMPLE
    .\scripts\iniciar.ps1 -Correo MSMail
    Usa el correo real solo esta vez, sin cambiar .env.
#>
param(
    [switch] $ReiniciarBD,
    [ValidateSet('Mailpit', 'MSMail')] [string] $Correo,
    [switch] $SinNavegador,
    [switch] $Minimizado
)

. "$PSScriptRoot\_comun.ps1"
Set-Location $Raiz

# 1. Configuración
$config = Read-Config
if (-not $config) {
    Copy-Item (Join-Path $Raiz '.env.example') $ArchivoEnv
    Write-Aviso 'Se creó el archivo .env a partir de .env.example.'
    Write-Aviso 'Pon tus contraseñas (y, si quieres, tus credenciales de MSMail), guarda y vuelve a correr este script.'
    notepad $ArchivoEnv
    exit 1
}
Assert-ConfigBasica $config
if ($Correo) { $config['EMAIL_PROVEEDOR'] = $Correo }
$proveedor = Assert-ConfigCorreo $config

if (-not (Get-Valor $config 'JWT_KEY')) {
    $llave = New-Secreto
    Set-Valor 'JWT_KEY' $llave
    $config['JWT_KEY'] = $llave
    Write-Paso 'Se generó JWT_KEY y se guardó en .env (así la sesión no se pierde al reiniciar el backend).'
}

$puertoBackend = [int](Get-Valor $config 'BACKEND_PUERTO' '5080')
$puertoFrontend = [int](Get-Valor $config 'FRONTEND_PUERTO' '5173')
$puertoMailpit = Get-Valor $config 'MAILPIT_WEB_PORT' '8025'

# 2. Docker
Start-DockerDesktop

# 3-4. Servidores anteriores y base de datos
$detenidos = (Stop-Servidor backend) + (Stop-Servidor frontend)
if ($detenidos -gt 0) { Write-Paso 'Se detuvieron el backend y el frontend que seguían abiertos.' }

if ($ReiniciarBD -or (Get-Valor $config 'REINICIAR_BD' 'false') -eq 'true') {
    Write-Paso 'Borrando la base de datos para empezar de cero...'
    Invoke-Externo { docker compose down -v }
}

Write-Paso 'Levantando MySQL y Mailpit...'
Invoke-Externo { docker compose up -d }
if ($LASTEXITCODE -ne 0) { throw 'No se pudieron levantar los contenedores. Revisa: docker compose up -d' }
Wait-MySql

Assert-PuertoLibre $puertoBackend 'backend'
Assert-PuertoLibre $puertoFrontend 'frontend'

if (-not (Test-Path (Join-Path $Raiz 'frontend\node_modules'))) {
    Write-Paso 'Instalando las dependencias del frontend (solo la primera vez)...'
    Push-Location (Join-Path $Raiz 'frontend')
    Invoke-Externo { npm.cmd install } -Modo Mostrar
    Pop-Location
}

# 5. Backend y frontend
Write-Paso 'Abriendo el backend y el frontend en sus ventanas...'
Start-Backend $config -Minimizado:$Minimizado
Start-Frontend $config -Minimizado:$Minimizado

# 6. Esperar y abrir
if (-not (Wait-Puerto $puertoBackend 180)) {
    throw 'El backend no arrancó. Revisa su ventana ("MiESCOM backend") para ver el error.'
}
if (-not (Wait-Puerto $puertoFrontend 90)) {
    throw 'El frontend no arrancó. Revisa su ventana ("MiESCOM frontend") para ver el error.'
}

$abrir = (Get-Valor $config 'ABRIR_NAVEGADOR' 'true') -eq 'true' -and -not $SinNavegador
if ($abrir) { Start-Process "http://localhost:$puertoFrontend" }

Write-Host ''
Write-Host 'MiESCOM está listo' -ForegroundColor Green
Write-Host "   Página:   http://localhost:$puertoFrontend"
Write-Host "   API:      http://localhost:$puertoBackend"
if ($proveedor -eq 'MSMail') {
    Write-Host '   Correos:  MSMail (se envían de verdad desde la cuenta institucional)'
} else {
    Write-Host "   Correos:  Mailpit, en http://localhost:$puertoMailpit (no se envían a nadie)"
}
Write-Host '   Detener:  .\scripts\detener.ps1'
