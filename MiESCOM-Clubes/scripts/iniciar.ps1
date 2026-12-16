<#
.SYNOPSIS
    Arranca todo con un solo comando: MiESCOM (si no está corriendo) y el servicio de clubes.

.DESCRIPTION
    Usa un solo archivo de configuración, el .env de la raíz del repositorio.
    1. Completa en .env lo que falte para clubes (contraseñas de su base de datos y claves compartidas).
    2. Arranca MiESCOM con su propio script, si no está corriendo.
    3. Levanta la base de datos de clubes y abre su backend y su frontend, cada uno en su ventana.
    4. Espera a que respondan y abre el navegador.

.EXAMPLE
    .\MiESCOM-Clubes\scripts\iniciar.ps1
    Arranque normal. Si ya estaba corriendo, reinicia solo clubes.

.EXAMPLE
    .\MiESCOM-Clubes\scripts\iniciar.ps1 -ReiniciarBD
    Borra la base de datos de clubes y la crea de nuevo. No toca la de MiESCOM.
#>
param(
    [switch] $ReiniciarBD,
    [switch] $SinNavegador,
    [switch] $Minimizado
)

. "$PSScriptRoot\_comun.ps1"
$iniciarMiEscom = Join-Path $Raiz 'scripts\iniciar.ps1'

# 1. Configuración
$config = Read-Config
if (-not $config) {
    # El de MiESCOM crea el .env, lo abre para poner las contraseñas y pide volver a correr.
    & $iniciarMiEscom
    exit 1
}
Assert-ConfigBasica $config
$proveedor = Assert-ConfigCorreo $config
$cambioMiEscom = Initialize-ConfigClubes $config

$puertoMiEscom = [int](Get-Valor $config 'BACKEND_PUERTO' '5080')
$puertoBackend = [int](Get-Valor $config 'CLUBES_BACKEND_PUERTO' '5081')
$puertoFrontend = [int](Get-Valor $config 'CLUBES_FRONTEND_PUERTO' '5174')

# 2. MiESCOM: ahí están las cuentas y los datos de los alumnos
if ($cambioMiEscom -or -not (Test-Puerto $puertoMiEscom)) {
    if ((Get-Valor $config 'REINICIAR_BD' 'false') -eq 'true') {
        Write-Aviso 'REINICIAR_BD=true en .env: la base de datos de MiESCOM se creará de cero (la de clubes se conserva).'
    }
    Write-Paso 'Arrancando MiESCOM...'
    & $iniciarMiEscom -SinNavegador -Minimizado:$Minimizado
} else {
    Write-Paso 'MiESCOM ya está corriendo.'
}

# 3. Clubes
Start-DockerDesktop
if ((Stop-ServidoresClubes) -gt 0) { Write-Paso 'Se detuvieron el backend y el frontend de clubes que seguían abiertos.' }

if ($ReiniciarBD) {
    Write-Paso 'Borrando la base de datos de clubes para empezar de cero...'
    Invoke-ComposeClubes 'down', '-v'
}
Write-Paso 'Levantando la base de datos de clubes...'
Invoke-ComposeClubes 'up', '-d'
if ($LASTEXITCODE -ne 0) { throw 'No se pudo levantar la base de datos de clubes. Revisa, desde MiESCOM-Clubes: docker compose --env-file ../.env up -d' }
Wait-MySqlClubes

Assert-PuertoLibre $puertoBackend 'backend de clubes'
Assert-PuertoLibre $puertoFrontend 'frontend de clubes'

# La primera vez, o si al actualizar el repositorio cambiaron las dependencias.
$frontend = Join-Path $RaizClubes 'frontend'
$instaladas = Join-Path $frontend 'node_modules\.package-lock.json'
if (-not (Test-Path $instaladas) -or (Get-Item (Join-Path $frontend 'package-lock.json')).LastWriteTime -gt (Get-Item $instaladas).LastWriteTime) {
    Write-Paso 'Instalando las dependencias del frontend de clubes...'
    Push-Location $frontend
    Invoke-Externo { npm.cmd install } -Modo Mostrar
    Pop-Location
    if (-not (Test-Path $instaladas)) { throw 'No se pudieron instalar las dependencias del frontend de clubes.' }
    (Get-Item $instaladas).LastWriteTime = Get-Date
}

Write-Paso 'Abriendo el backend y el frontend de clubes en sus ventanas...'
Set-EntornoClubes $config
Start-Ventana 'Clubes-backend' $RaizClubes "dotnet run --project backend/MiESCOM.Clubes.Api -- --urls http://localhost:$puertoBackend" -Minimizado:$Minimizado
Start-Ventana 'Clubes-frontend' $frontend "npm.cmd run dev -- --port $puertoFrontend --strictPort" -Minimizado:$Minimizado

# 4. Esperar y abrir
if (-not (Wait-Puerto $puertoBackend 180)) {
    throw 'El backend de clubes no arrancó. Revisa su ventana ("MiESCOM Clubes-backend") para ver el error.'
}
if (-not (Wait-Puerto $puertoFrontend 90)) {
    throw 'El frontend de clubes no arrancó. Revisa su ventana ("MiESCOM Clubes-frontend") para ver el error.'
}

if ((Get-Valor $config 'ABRIR_NAVEGADOR' 'true') -eq 'true' -and -not $SinNavegador) {
    Start-Process "http://localhost:$puertoFrontend/vista-previa"
}

Write-Host ''
Write-Host 'Todo está listo' -ForegroundColor Green
Write-Host "   Vista por rol:    http://localhost:$puertoFrontend/vista-previa"
Write-Host "   Alumnos:          http://localhost:$puertoFrontend"
Write-Host "   Gestión:          http://localhost:$puertoFrontend/gestion"
Write-Host "   API de clubes:    http://localhost:$puertoBackend"
Write-Host "   MiESCOM:          http://localhost:$(Get-Valor $config 'FRONTEND_PUERTO' '5173')"
if ($proveedor -eq 'MSMail') {
    Write-Host '   Correos:          MSMail (se envían de verdad desde la cuenta institucional)'
} else {
    Write-Host "   Correos:          Mailpit, en http://localhost:$(Get-Valor $config 'MAILPIT_WEB_PORT' '8025') (no se envían a nadie)"
}
Write-Host '   Detener todo:     .\MiESCOM-Clubes\scripts\detener.ps1'
