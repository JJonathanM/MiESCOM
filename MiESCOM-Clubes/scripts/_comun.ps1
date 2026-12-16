# Funciones de los scripts de clubes. Parte de las de MiESCOM: leer y escribir .env, Docker y ventanas.
# No se ejecuta solo: los demás scripts lo cargan con ". $PSScriptRoot\_comun.ps1".
#
# Hay un solo archivo de configuración para los dos servicios: el .env de la raíz del repositorio.

$script:RaizClubes = Split-Path $PSScriptRoot -Parent
. (Join-Path (Split-Path $script:RaizClubes -Parent) 'scripts\_comun.ps1')

# docker compose de clubes, con el .env de la raíz.
function Invoke-ComposeClubes([string[]] $argumentos, [string] $Modo = 'Ocultar') {
    Push-Location $script:RaizClubes
    try { Invoke-Externo { docker compose --env-file $script:ArchivoEnv @argumentos } -Modo $Modo } finally { Pop-Location }
}

function Wait-MySqlClubes {
    $limite = (Get-Date).AddMinutes(3)
    while ($true) {
        $id = Invoke-ComposeClubes 'ps', '-q', 'mysql-clubes' -Modo Salida
        if ($id -and (Invoke-Externo { docker inspect -f '{{.State.Health.Status}}' $id } -Modo Salida) -eq 'healthy') { return }
        if ((Get-Date) -gt $limite) { throw 'La base de datos de clubes no quedó lista a tiempo. Revisa: docker logs miescom-clubes-mysql' }
        Start-Sleep -Seconds 2
    }
}

# Completa en .env lo que falte para clubes. Devuelve $true si cambió algo que MiESCOM lee al arrancar.
function Initialize-ConfigClubes($config) {
    # Antes clubes tenía su propio .env: se conservan sus contraseñas, con las que se creó su base de datos.
    $anterior = Join-Path $script:RaizClubes '.env'
    if ((Test-Path $anterior) -and -not (Get-Valor $config 'CLUBES_MYSQL_PASSWORD')) {
        $propio = $script:ArchivoEnv
        $script:ArchivoEnv = $anterior
        try { $viejo = Read-Config } finally { $script:ArchivoEnv = $propio }
        foreach ($clave in 'MYSQL_PASSWORD', 'MYSQL_ROOT_PASSWORD', 'MYSQL_PORT', 'BACKEND_PUERTO', 'FRONTEND_PUERTO') {
            $valor = Get-Valor $viejo $clave
            if ($valor) {
                $config["CLUBES_$clave"] = $valor
                # Entre comillas simples, por si la contraseña tiene $ o #.
                Set-Valor "CLUBES_$clave" "'$valor'"
            }
        }
        Write-Paso 'Se pasó la configuración de MiESCOM-Clubes\.env al .env de la raíz. Ese archivo ya no se usa; puedes borrarlo.'
    }

    foreach ($clave in 'CLUBES_MYSQL_PASSWORD', 'CLUBES_MYSQL_ROOT_PASSWORD') {
        if (-not (Get-Valor $config $clave)) {
            $config[$clave] = (New-Secreto 24) -replace '[+/=]', ''
            Set-Valor $clave $config[$clave]
        }
    }

    # Las que comparten los dos servicios: firmar las sesiones y consultar los datos del alumno.
    $cambioMiEscom = $false
    foreach ($clave in 'JWT_KEY', 'INTEGRACION_CLIENT_ID', 'INTEGRACION_CLIENT_SECRET') {
        if (-not (Get-Valor $config $clave)) {
            $config[$clave] = if ($clave -eq 'INTEGRACION_CLIENT_ID') { 'miescom-clubes' } else { New-Secreto }
            Set-Valor $clave $config[$clave]
            $cambioMiEscom = $true
        }
    }
    return $cambioMiEscom
}

# Variables que recibe el backend de clubes. El correo y la sesión se configuran igual que en MiESCOM.
function Set-EntornoClubes($config) {
    Set-EntornoBackend $config
    Remove-Item env:ConnectionStrings__MiEscom, env:Integracion__ClientId, env:Integracion__ClientSecret, env:DatosDePrueba__Archivo -ErrorAction SilentlyContinue

    $env:ConnectionStrings__MiEscomClubes = "server=127.0.0.1;port=$(Get-Valor $config 'CLUBES_MYSQL_PORT' '3307');database=miescom_clubes;user=miescom_clubes;password=$(Get-Valor $config 'CLUBES_MYSQL_PASSWORD')"
    $env:MiEscom__BaseUrl = "http://localhost:$(Get-Valor $config 'BACKEND_PUERTO' '5080')"
    $env:MiEscom__IntegracionClientId = Get-Valor $config 'INTEGRACION_CLIENT_ID'
    $env:MiEscom__IntegracionClientSecret = Get-Valor $config 'INTEGRACION_CLIENT_SECRET'
    $env:Email__LoginUrl = "http://localhost:$(Get-Valor $config 'CLUBES_FRONTEND_PUERTO' '5174')"
    $env:DatosDeEjemplo = Get-Valor $config 'CLUBES_DATOS_EJEMPLO' 'true'

    # Las usa Vite para reenviar a cada servicio.
    $env:CLUBES_API_URL = "http://localhost:$(Get-Valor $config 'CLUBES_BACKEND_PUERTO' '5081')"
    $env:MIESCOM_API_URL = $env:MiEscom__BaseUrl
}

# Detiene el backend y el frontend de clubes de ESTA carpeta, los haya abierto iniciar.ps1 o no.
function Stop-ServidoresClubes {
    $vite = Join-Path $script:RaizClubes 'frontend\node_modules'
    # Primero las ventanas (con todo lo que abrieron) y luego lo que se haya iniciado a mano.
    $procesos = @(Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" | Where-Object {
        (Test-Contiene $_.CommandLine '# MiESCOM-Clubes-') -and (Test-Contiene $_.CommandLine $script:Raiz) -and $_.ProcessId -ne $PID
    })
    $procesos += @(Get-CimInstance Win32_Process -Filter "Name='MiESCOM.Clubes.Api.exe'" | Where-Object {
        Test-Contiene $_.ExecutablePath $script:RaizClubes
    })
    $procesos += @(Get-CimInstance Win32_Process -Filter "Name='node.exe'" | Where-Object {
        (Test-Contiene $_.CommandLine $vite) -and (Test-Contiene $_.CommandLine 'vite')
    })
    foreach ($p in $procesos) { Invoke-Externo { taskkill /PID $p.ProcessId /T /F } }
    return $procesos.Count
}
