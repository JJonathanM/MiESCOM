<#
.SYNOPSIS
    Detiene clubes y MiESCOM: los backends y los frontends de los dos.

.EXAMPLE
    .\MiESCOM-Clubes\scripts\detener.ps1
    Las bases de datos siguen corriendo.

.EXAMPLE
    .\MiESCOM-Clubes\scripts\detener.ps1 -Docker
    También detiene las bases de datos y Mailpit (los datos se conservan).
#>
param([switch] $Docker)

. "$PSScriptRoot\_comun.ps1"

if ((Stop-ServidoresClubes) -gt 0) { Write-Paso 'Se detuvieron el backend y el frontend de clubes.' } else { Write-Paso 'Clubes no estaba corriendo.' }
if ($Docker -and (Test-Docker)) {
    Invoke-ComposeClubes 'stop'
    Write-Paso 'Se detuvo la base de datos de clubes (los datos se conservan).'
}

Write-Paso 'MiESCOM:'
& (Join-Path $Raiz 'scripts\detener.ps1') -Docker:$Docker
