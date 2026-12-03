<#
.SYNOPSIS
    Borra cuentas de la base de datos de desarrollo para poder repetir el registro (por ejemplo,
    en una demostración). Los alumnos de prueba se conservan; solo se borra su cuenta de usuario.

.DESCRIPTION
    Usa el MySQL de docker-compose y la contraseña del archivo .env. También vacía Mailpit, para
    que en la demostración solo aparezca el correo nuevo. Al borrar la cuenta también se quita
    un bloqueo por intentos fallidos.

.EXAMPLE
    .\scripts\reiniciar-registro.ps1
    Borra todas las cuentas.

.EXAMPLE
    .\scripts\reiniciar-registro.ps1 2099630001
    Borra solo la cuenta de esa boleta.

.EXAMPLE
    .\scripts\reiniciar-registro.ps1 -ConservarCorreos
    Borra las cuentas pero deja los correos en Mailpit.
#>
param(
    [ValidatePattern('^\d{10}$')]
    [string] $Boleta,

    [switch] $ConservarCorreos,

    # Solo para pruebas con otros contenedores o puertos.
    [string] $Contenedor = 'miescom-mysql',
    [string] $MailpitUrl
)

. "$PSScriptRoot\_comun.ps1"

$config = Read-Config
if (-not $config -or -not (Get-Valor $config 'MYSQL_PASSWORD')) {
    throw "No existe el archivo .env o no tiene MYSQL_PASSWORD. Copia .env.example como .env (ver la guía rápida)."
}
if (-not $MailpitUrl) { $MailpitUrl = "http://localhost:$(Get-Valor $config 'MAILPIT_WEB_PORT' '8025')" }
$password = Get-Valor $config 'MYSQL_PASSWORD'

# La boleta ya se validó como 10 dígitos, así que puede ir en el SQL sin riesgo.
$filtro = if ($Boleta) { "WHERE boleta = '$Boleta'" } else { '' }
$sql = "DELETE FROM usuario $filtro; SELECT ROW_COUNT();"

$borradas = Invoke-Externo { docker exec -e "MYSQL_PWD=$password" $Contenedor mysql -u miescom -N miescom -e $sql } -Modo Salida
if ($LASTEXITCODE -ne 0) {
    throw "No se pudo entrar a MySQL. ¿Está abierto Docker Desktop y corriendo la base de datos? (docker compose up -d)"
}

if ($Boleta) {
    if ([int]$borradas -gt 0) { "Se borró la cuenta de la boleta $Boleta." } else { "La boleta $Boleta no tenía cuenta." }
} else {
    "Cuentas borradas: $borradas."
}

if (-not $ConservarCorreos) {
    try {
        Invoke-RestMethod -Method Delete -Uri "$MailpitUrl/api/v1/messages" | Out-Null
        'Correos de Mailpit borrados.'
    } catch {
        'Mailpit no respondió; los correos anteriores siguen ahí.'
    }
}

'Listo: ya puedes repetir el registro.'
