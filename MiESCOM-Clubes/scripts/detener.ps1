param([switch] $Docker)

$raiz = Split-Path $PSScriptRoot -Parent
Set-Location $raiz

foreach ($marca in 'MiESCOM-Clubes-backend', 'MiESCOM-Clubes-frontend') {
    $ventanas = Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
        Where-Object { $_.CommandLine -and $_.CommandLine.IndexOf($marca, [StringComparison]::OrdinalIgnoreCase) -ge 0 }
    foreach ($v in $ventanas) {
        taskkill /PID $v.ProcessId /T /F *> $null
    }
}

if ($Docker) {
    docker compose down
}
