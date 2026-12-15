# Funciones compartidas por los scripts de MiESCOM (iniciar, detener, correo, reiniciar-registro).
# No se ejecuta solo: los demás scripts lo cargan con ". $PSScriptRoot\_comun.ps1".

$ErrorActionPreference = 'Stop'
$script:Raiz = Split-Path $PSScriptRoot -Parent
$script:ArchivoEnv = Join-Path $script:Raiz '.env'

function Write-Paso([string] $texto) { Write-Host "-> $texto" -ForegroundColor Cyan }
function Write-Aviso([string] $texto) { Write-Host "   $texto" -ForegroundColor Yellow }

function Test-Contiene([string] $texto, [string] $parte) {
    return $texto -and $texto.IndexOf($parte, [StringComparison]::OrdinalIgnoreCase) -ge 0
}

# Ejecuta un programa externo (docker, taskkill, npm). En Windows PowerShell 5.1, si un programa
# escribe en stderr (docker lo hace aunque todo salga bien) y $ErrorActionPreference es Stop,
# el script se detendría; aquí se evita. El código de salida queda en $LASTEXITCODE.
#   Ocultar: descarta toda la salida.  Salida: devuelve stdout.  Mostrar: la muestra en pantalla.
function Invoke-Externo([scriptblock] $bloque, [ValidateSet('Ocultar', 'Salida', 'Mostrar')] [string] $Modo = 'Ocultar') {
    $anterior = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        switch ($Modo) {
            'Ocultar' { & $bloque *> $null }
            'Salida' { & $bloque 2>$null }
            'Mostrar' { & $bloque }
        }
    } finally {
        $ErrorActionPreference = $anterior
    }
}

# ---------- Configuración (.env) ----------

# Lee .env (CLAVE=valor). Ignora líneas vacías y comentarios (#). Acepta valores entre comillas.
function Read-Config {
    if (-not (Test-Path $script:ArchivoEnv)) { return $null }
    $config = @{}
    foreach ($linea in Get-Content $script:ArchivoEnv -Encoding UTF8) {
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
    return $config
}

function Get-Valor($config, [string] $clave, [string] $defecto = '') {
    if ($config.ContainsKey($clave) -and $config[$clave] -ne '') { return $config[$clave] }
    return $defecto
}

# Escribe o reemplaza CLAVE=valor en .env, sin tocar las demás líneas.
function Set-Valor([string] $clave, [string] $valor) {
    $lineas = [System.Collections.Generic.List[string]]::new()
    if (Test-Path $script:ArchivoEnv) { $lineas.AddRange([string[]](Get-Content $script:ArchivoEnv -Encoding UTF8)) }
    $patron = '^\s*' + [regex]::Escape($clave) + '\s*='
    $indice = -1
    for ($i = 0; $i -lt $lineas.Count; $i++) { if ($lineas[$i] -match $patron) { $indice = $i; break } }
    if ($indice -ge 0) { $lineas[$indice] = "$clave=$valor" } else { $lineas.Add("$clave=$valor") }
    [IO.File]::WriteAllLines($script:ArchivoEnv, $lineas, (New-Object System.Text.UTF8Encoding $false))
}

# Texto aleatorio seguro en Base64 (compatible con Windows PowerShell 5.1).
function New-Secreto([int] $bytes = 48) {
    $buffer = New-Object byte[] $bytes
    $generador = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generador.GetBytes($buffer) } finally { $generador.Dispose() }
    return [Convert]::ToBase64String($buffer)
}

function Assert-ConfigBasica($config) {
    $ejemplos = @('cambia-esta-contrasena', 'cambia-esta-otra-contrasena', '')
    foreach ($clave in 'MYSQL_PASSWORD', 'MYSQL_ROOT_PASSWORD') {
        if ($ejemplos -contains (Get-Valor $config $clave)) {
            throw "Falta definir $clave en el archivo .env (ábrelo con: notepad .env)."
        }
    }
    if ((Get-Valor $config 'MYSQL_PASSWORD').Contains(';')) {
        throw "MYSQL_PASSWORD no puede contener ';'. Cámbiala en .env (y borra la base de datos con -ReiniciarBD)."
    }
}

function Assert-ConfigCorreo($config) {
    $proveedor = Get-Valor $config 'EMAIL_PROVEEDOR' 'Mailpit'
    if ($proveedor -notin 'Mailpit', 'MSMail') {
        throw "EMAIL_PROVEEDOR en .env debe ser Mailpit o MSMail (ahora: $proveedor)."
    }
    if ($proveedor -eq 'MSMail') {
        $faltan = 'MSMAIL_ID', 'MSMAIL_NAME', 'MSMAIL_CODE' | Where-Object { -not (Get-Valor $config $_) }
        if ($faltan) { throw "Para usar MSMail faltan en .env: $($faltan -join ', ')." }
    }
    return $proveedor
}

# Variables de entorno que recibe el backend (tienen prioridad sobre appsettings y user-secrets).
function Set-EntornoBackend($config) {
    $puertoMySql = Get-Valor $config 'MYSQL_PORT' '3306'
    $env:ConnectionStrings__MiEscom = "server=127.0.0.1;port=$puertoMySql;database=miescom;user=miescom;password=$(Get-Valor $config 'MYSQL_PASSWORD')"
    $env:Email__Proveedor = Get-Valor $config 'EMAIL_PROVEEDOR' 'Mailpit'
    $env:Email__MailpitPort = Get-Valor $config 'MAILPIT_SMTP_PORT' '1025'
    $env:Email__LoginUrl = "http://localhost:$(Get-Valor $config 'FRONTEND_PUERTO' '5173')"

    $mapa = [ordered]@{
        'MSMAIL_URL'                = 'MSMail__BaseUrl'
        'MSMAIL_ID'                 = 'MSMail__Id'
        'MSMAIL_NAME'               = 'MSMail__Name'
        'MSMAIL_CODE'               = 'MSMail__Code'
        'JWT_KEY'                   = 'Jwt__Key'
        'INTEGRACION_CLIENT_ID'     = 'Integracion__ClientId'
        'INTEGRACION_CLIENT_SECRET' = 'Integracion__ClientSecret'
    }
    foreach ($par in $mapa.GetEnumerator()) {
        $valor = Get-Valor $config $par.Key
        if ($valor) { Set-Item "env:$($par.Value)" $valor } else { Remove-Item "env:$($par.Value)" -ErrorAction SilentlyContinue }
    }

    $archivo = Get-Valor $config 'DATOS_PRUEBA_ARCHIVO'
    if ($archivo) {
        if (-not [IO.Path]::IsPathRooted($archivo)) { $archivo = Join-Path $script:Raiz $archivo }
        $env:DatosDePrueba__Archivo = [IO.Path]::GetFullPath($archivo)
    } else {
        Remove-Item env:DatosDePrueba__Archivo -ErrorAction SilentlyContinue
    }
}

# ---------- Docker ----------

function Test-Docker {
    Invoke-Externo { docker version --format '{{.Server.Version}}' }
    return $LASTEXITCODE -eq 0
}

function Start-DockerDesktop {
    if (Test-Docker) { return }
    $exe = Join-Path $env:ProgramFiles 'Docker\Docker\Docker Desktop.exe'
    if (-not (Test-Path $exe)) { throw 'Docker Desktop no está instalado (winget install --id Docker.DockerDesktop --exact).' }
    Write-Paso 'Abriendo Docker Desktop (puede tardar un minuto)...'
    Start-Process $exe
    $limite = (Get-Date).AddMinutes(4)
    while (-not (Test-Docker)) {
        if ((Get-Date) -gt $limite) { throw 'Docker Desktop no arrancó a tiempo. Ábrelo a mano y vuelve a intentarlo.' }
        Start-Sleep -Seconds 3
    }
}

function Wait-MySql {
    $limite = (Get-Date).AddMinutes(3)
    while ($true) {
        $id = Invoke-Externo { docker compose ps -q mysql } -Modo Salida
        if ($id) {
            $estado = Invoke-Externo { docker inspect -f '{{.State.Health.Status}}' $id } -Modo Salida
            if ($estado -eq 'healthy') { return }
        }
        if ((Get-Date) -gt $limite) { throw 'MySQL no quedó listo a tiempo. Revisa: docker compose logs mysql' }
        Start-Sleep -Seconds 2
    }
}

# ---------- Servidores ----------

function Test-Puerto([int] $puerto) {
    return [bool](Get-NetTCPConnection -LocalPort $puerto -State Listen -ErrorAction SilentlyContinue)
}

function Wait-Puerto([int] $puerto, [int] $segundos) {
    $limite = (Get-Date).AddSeconds($segundos)
    while (-not (Test-Puerto $puerto)) {
        if ((Get-Date) -gt $limite) { return $false }
        Start-Sleep -Seconds 1
    }
    return $true
}

# Detiene el backend o el frontend de ESTA carpeta: las ventanas que abrió iniciar.ps1 y los
# servidores iniciados a mano en otra terminal. No toca procesos de otras carpetas.
function Stop-Servidor([ValidateSet('backend', 'frontend')] [string] $cual) {
    $detenidos = 0
    $ventanas = Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
        Where-Object { (Test-Contiene $_.CommandLine "MiESCOM-$cual") -and (Test-Contiene $_.CommandLine $script:Raiz) -and $_.ProcessId -ne $PID }
    foreach ($v in $ventanas) { Invoke-Externo { taskkill /PID $v.ProcessId /T /F }; $detenidos++ }

    $procesos = if ($cual -eq 'backend') {
        Get-CimInstance Win32_Process -Filter "Name='MiESCOM.Api.exe'" | Where-Object { Test-Contiene $_.ExecutablePath $script:Raiz }
    } else {
        Get-CimInstance Win32_Process -Filter "Name='node.exe'" |
            Where-Object { (Test-Contiene $_.CommandLine (Join-Path $script:Raiz 'frontend\node_modules')) -and (Test-Contiene $_.CommandLine 'vite') }
    }
    foreach ($p in $procesos) { Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue; $detenidos++ }
    return $detenidos
}

function Assert-PuertoLibre([int] $puerto, [string] $nombre) {
    $conexion = Get-NetTCPConnection -LocalPort $puerto -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($conexion) {
        $proceso = Get-Process -Id $conexion.OwningProcess -ErrorAction SilentlyContinue
        throw "El puerto $puerto ($nombre) lo ocupa otro programa: $($proceso.ProcessName) (PID $($conexion.OwningProcess)). Ciérralo o cambia el puerto en .env."
    }
}

function Start-Ventana([string] $cual, [string] $carpeta, [string] $comando, [switch] $Minimizado) {
    $titulo = "MiESCOM $cual"
    # La marca "MiESCOM-<cual>" y la ruta permiten que detener.ps1 encuentre esta ventana.
    $script = "`$host.UI.RawUI.WindowTitle = '$titulo'; Set-Location -LiteralPath '$carpeta'; $comando # MiESCOM-$cual $script:Raiz"
    $estilo = if ($Minimizado) { 'Minimized' } else { 'Normal' }
    Start-Process powershell -ArgumentList "-NoExit -NoProfile -ExecutionPolicy Bypass -Command $script" -WindowStyle $estilo | Out-Null
}

function Start-Backend($config, [switch] $Minimizado) {
    Set-EntornoBackend $config
    $puerto = Get-Valor $config 'BACKEND_PUERTO' '5080'
    Start-Ventana 'backend' $script:Raiz "dotnet run --project backend/MiESCOM.Api -- --urls http://localhost:$puerto" -Minimizado:$Minimizado
}

function Start-Frontend($config, [switch] $Minimizado) {
    $env:MIESCOM_API_URL = "http://localhost:$(Get-Valor $config 'BACKEND_PUERTO' '5080')"
    $env:CLUBES_API_URL = Get-Valor $config 'CLUBES_API_URL' 'http://localhost:5081'
    $puerto = Get-Valor $config 'FRONTEND_PUERTO' '5173'
    Start-Ventana 'frontend' (Join-Path $script:Raiz 'frontend') "npm.cmd run dev -- --port $puerto --strictPort" -Minimizado:$Minimizado
}
