<#
.SYNOPSIS
    Cambia por dónde salen los correos: Mailpit (pruebas, no se envían) o MSMail (correo real).

.DESCRIPTION
    Guarda la opción en .env (EMAIL_PROVEEDOR). Si el backend está corriendo, lo reinicia para
    que la tome; si no, se usará la próxima vez que corras iniciar.ps1.
    Para MSMail, antes hay que poner MSMAIL_ID, MSMAIL_NAME y MSMAIL_CODE en .env.

.EXAMPLE
    .\scripts\correo.ps1 MSMail

.EXAMPLE
    .\scripts\correo.ps1 Mailpit
#>
param(
    [Parameter(Mandatory)] [ValidateSet('Mailpit', 'MSMail')] [string] $Proveedor,
    [switch] $Minimizado
)

. "$PSScriptRoot\_comun.ps1"
Set-Location $Raiz

$config = Read-Config
if (-not $config) { throw 'No existe el archivo .env. Corre primero .\scripts\iniciar.ps1.' }
$config['EMAIL_PROVEEDOR'] = $Proveedor
Assert-ConfigCorreo $config | Out-Null

Set-Valor 'EMAIL_PROVEEDOR' $Proveedor
Write-Paso "Correo: $Proveedor (guardado en .env)."

$puerto = [int](Get-Valor $config 'BACKEND_PUERTO' '5080')
if (Test-Puerto $puerto) {
    Write-Paso 'Reiniciando el backend para que use el cambio...'
    Stop-Servidor backend | Out-Null
    $limite = (Get-Date).AddSeconds(20)
    while ((Test-Puerto $puerto) -and (Get-Date) -lt $limite) { Start-Sleep -Milliseconds 500 }
    Assert-PuertoLibre $puerto 'backend'
    Start-Backend $config -Minimizado:$Minimizado
    if (-not (Wait-Puerto $puerto 180)) { throw 'El backend no arrancó. Revisa su ventana ("MiESCOM backend").' }
    Write-Paso 'Listo: el backend ya usa el nuevo correo.'
} else {
    Write-Paso 'El backend no está corriendo; se usará la próxima vez que corras .\scripts\iniciar.ps1.'
}
