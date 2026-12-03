<#
.SYNOPSIS
    Detiene el backend y el frontend de MiESCOM (las ventanas que abrió iniciar.ps1 o los
    servidores iniciados a mano en otra terminal).

.EXAMPLE
    .\scripts\detener.ps1
    Detiene el backend y el frontend. MySQL y Mailpit siguen corriendo.

.EXAMPLE
    .\scripts\detener.ps1 -Docker
    También detiene MySQL y Mailpit (los datos se conservan).
#>
param([switch] $Docker)

. "$PSScriptRoot\_comun.ps1"
Set-Location $Raiz

$detenidos = (Stop-Servidor backend) + (Stop-Servidor frontend)
if ($detenidos -gt 0) { Write-Paso 'Se detuvieron el backend y el frontend.' } else { Write-Paso 'El backend y el frontend no estaban corriendo.' }

if ($Docker) {
    if (Test-Docker) {
        Invoke-Externo { docker compose stop }
        Write-Paso 'Se detuvieron MySQL y Mailpit (los datos se conservan).'
    } else {
        Write-Paso 'Docker Desktop no está abierto; no hay contenedores que detener.'
    }
}
