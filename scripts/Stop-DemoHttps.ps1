$ErrorActionPreference = 'Stop'
$repoDirectory = Split-Path -Parent $PSScriptRoot
$statePath = Join-Path $repoDirectory '.demo-https\session.json'
if (!(Test-Path -LiteralPath $statePath)) { Write-Host 'Khong co phien demo da luu.'; exit 0 }
$session = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
foreach ($entry in @($session.Tunnel, $session.App)) {
    $process = Get-Process -Id $entry.Id -ErrorAction SilentlyContinue
    if ($null -ne $process -and $process.StartTime.ToUniversalTime().Ticks -eq [long]$entry.StartTicks) {
        Stop-Process -Id $process.Id
        Write-Host "Da dung tien trinh demo $($process.Id)."
    }
}
Write-Host 'Da dung demo HTTPS. Code va CSDL duoc giu nguyen.'
