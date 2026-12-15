param(
    [switch] $ReiniciarBD,
    [switch] $SinNavegador
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$envFile = Join-Path $raiz '.env'
Set-Location $raiz

if (-not (Test-Path $envFile)) {
    Copy-Item (Join-Path $raiz '.env.example') $envFile
    Write-Host 'Se creó .env desde .env.example. Configúralo y vuelve a correr este script.' -ForegroundColor Yellow
    exit 1
}

$config = @{}
foreach ($linea in Get-Content $envFile -Encoding UTF8) {
    $l = $linea.Trim()
    if (-not $l -or $l.StartsWith('#')) { continue }
    $i = $l.IndexOf('=')
    if ($i -lt 1) { continue }
    $clave = $l.Substring(0, $i).Trim()
    $valor = $l.Substring($i + 1).Trim()
    if ($valor.Length -ge 2 -and (($valor[0] -eq '"' -and $valor[-1] -eq '"') -or ($valor[0] -eq "'" -and $valor[-1] -eq "'"))) {
        $valor = $valor.Substring(1, $valor.Length - 2)
    }
    $config[$clave] = $valor
}

function Valor([string] $k, [string] $defecto = '') {
    if ($config.ContainsKey($k) -and $config[$k] -ne '') { return $config[$k] }
    return $defecto
}

$puertoMysql = Valor 'MYSQL_PORT' '3307'
$puertoBackend = Valor 'BACKEND_PUERTO' '5081'
$puertoFrontend = Valor 'FRONTEND_PUERTO' '5174'

if ($ReiniciarBD) {
    Write-Host '-> Reiniciando base de datos de Clubes...' -ForegroundColor Cyan
    docker compose down -v | Out-Null
}

Write-Host '-> Levantando MySQL de Clubes (puerto 3307)...' -ForegroundColor Cyan
docker compose up -d | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'No se pudo levantar MySQL de Clubes. Verifica que Docker Desktop esté abierto.' }

$limite = (Get-Date).AddMinutes(2)
while ($true) {
    $id = docker compose ps -q mysql-clubes 2>$null
    if ($id) {
        $estado = docker inspect -f '{{.State.Health.Status}}' $id 2>$null
        if ($estado -eq 'healthy') { break }
    }
    if ((Get-Date) -gt $limite) { throw 'MySQL de Clubes no estuvo listo a tiempo.' }
    Start-Sleep -Seconds 2
}

if (-not (Test-Path (Join-Path $raiz 'frontend\node_modules'))) {
    Write-Host '-> Instalando dependencias del frontend de Clubes...' -ForegroundColor Cyan
    Push-Location (Join-Path $raiz 'frontend')
    npm.cmd install
    Pop-Location
}

$env:ConnectionStrings__MiEscomClubes = "server=127.0.0.1;port=$puertoMysql;database=miescom_clubes;user=miescom_clubes;password=$(Valor 'MYSQL_PASSWORD')"
$env:Jwt__Key = Valor 'JWT_KEY'
$env:MiEscom__BaseUrl = Valor 'MIESCOM_API_URL' 'http://localhost:5080'
$env:MiEscom__IntegracionClientId = Valor 'MIESCOM_INTEGRACION_CLIENT_ID'
$env:MiEscom__IntegracionClientSecret = Valor 'MIESCOM_INTEGRACION_CLIENT_SECRET'
$env:Email__MailpitPort = Valor 'MAILPIT_SMTP_PORT' '1025'
$env:Email__Habilitado = Valor 'EMAIL_HABILITADO' 'true'
$env:CLUBES_API_URL = "http://localhost:$puertoBackend"

Write-Host '-> Abriendo backend (5081) y frontend (5174) de Clubes...' -ForegroundColor Cyan
$cmdBack = "`$host.UI.RawUI.WindowTitle = 'MiESCOM-Clubes backend'; Set-Location -LiteralPath '$raiz'; dotnet run --project backend/MiESCOM.Clubes.Api -- --urls http://localhost:$puertoBackend # MiESCOM-Clubes-backend"
$cmdFront = "`$host.UI.RawUI.WindowTitle = 'MiESCOM-Clubes frontend'; Set-Location -LiteralPath '$(Join-Path $raiz 'frontend')'; npm.cmd run dev -- --port $puertoFrontend --strictPort # MiESCOM-Clubes-frontend"

Start-Process powershell -ArgumentList "-NoExit -NoProfile -ExecutionPolicy Bypass -Command $cmdBack" | Out-Null
Start-Process powershell -ArgumentList "-NoExit -NoProfile -ExecutionPolicy Bypass -Command $cmdFront" | Out-Null

$espera = (Get-Date).AddSeconds(90)
while (-not (Get-NetTCPConnection -LocalPort ([int]$puertoBackend) -State Listen -ErrorAction SilentlyContinue)) {
    if ((Get-Date) -gt $espera) { throw "El backend de Clubes no respondió en el puerto $puertoBackend." }
    Start-Sleep -Seconds 1
}
while (-not (Get-NetTCPConnection -LocalPort ([int]$puertoFrontend) -State Listen -ErrorAction SilentlyContinue)) {
    if ((Get-Date) -gt $espera) { throw "El frontend de Clubes no respondió en el puerto $puertoFrontend." }
    Start-Sleep -Seconds 1
}

if (-not $SinNavegador) {
    Start-Process "http://localhost:$puertoFrontend"
}

Write-Host ''
Write-Host 'MiESCOM-Clubes está listo' -ForegroundColor Green
Write-Host "   Panel gestión: http://localhost:$puertoFrontend"
Write-Host "   API / Swagger: http://localhost:$puertoBackend"
