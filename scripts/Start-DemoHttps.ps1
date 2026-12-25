param([int]$Port = 5168, [switch]$NoBrowser, [string]$ConnectionString = "")
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repoDirectory = Split-Path -Parent $PSScriptRoot
$demoDirectory = Join-Path $repoDirectory '.demo-https'
$siteDirectory = Join-Path $demoDirectory 'site'
$statePath = Join-Path $demoDirectory 'session.json'
$appProcess = $null
$tunnelProcess = $null
New-Item -ItemType Directory -Path $siteDirectory -Force | Out-Null

function Test-SavedProcess($entry) {
    $process = Get-Process -Id $entry.Id -ErrorAction SilentlyContinue
    return $null -ne $process -and $process.StartTime.ToUniversalTime().Ticks -eq [long]$entry.StartTicks
}
if (Test-Path -LiteralPath $statePath) {
    $previous = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
    if ((Test-SavedProcess $previous.App) -and (Test-SavedProcess $previous.Tunnel)) {
        Write-Host "Demo dang chay: $($previous.Url)/ChamCong/QuetQr" -ForegroundColor Green
        if (!$NoBrowser) { Start-Process "$($previous.Url)/ChamCong/ManHinhQr" }
        exit 0
    }
    if ((Test-SavedProcess $previous.App) -or (Test-SavedProcess $previous.Tunnel)) {
        throw 'Phien demo cu chua dung het. Chay DungDemoHTTPS.cmd roi thu lai.'
    }
}
if ($Port -lt 1024 -or $Port -gt 65535) { throw 'Port phai nam trong 1024..65535.' }
if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) {
    throw "Cong $Port dang duoc dung. Khong dung tien trinh khac; chon Port khac."
}
Get-Command dotnet -ErrorAction Stop | Out-Null
$configuration = Get-Content -LiteralPath (Join-Path $repoDirectory 'DACN_Nhom2\appsettings.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if (!$ConnectionString) {
    $ConnectionString = [Environment]::GetEnvironmentVariable('ConnectionStrings__DefaultConnection')
    if (!$ConnectionString) { $ConnectionString = $configuration.ConnectionStrings.DefaultConnection }
}
$connection = New-Object System.Data.SqlClient.SqlConnection $ConnectionString
$appLog = Join-Path $demoDirectory 'web.stdout.log'
$appError = Join-Path $demoDirectory 'web.stderr.log'
$tunnelLog = Join-Path $demoDirectory 'tunnel.stderr.log'
$tunnelOutput = Join-Path $demoDirectory 'tunnel.stdout.log'
try {
    Write-Host 'Dang bien dich ban demo rieng (khong khoa DLL cua Visual Studio)...'
    & dotnet publish (Join-Path $repoDirectory 'DACN_Nhom2\DACN_Nhom2.csproj') -c Release -o $siteDirectory -p:UseSharedCompilation=false --nologo -v:minimal
    if ($LASTEXITCODE -ne 0) { throw 'Build khong thanh cong. Chua mo HTTPS.' }

    # Chi them/cap nhat schema can thiet. Khong xoa, reset hay nap lai du lieu.
    $connection.Open()
    $databaseName = $connection.Database
    Write-Host "CSDL dang su dung: $databaseName"
    foreach ($migration in @('scheduling_attendance_setup.sql', 'attendance_punctuality_upgrade.sql', 'dining_batch_upgrade.sql', 'attendance_qr_upgrade.sql')) {
        $sql = Get-Content -LiteralPath (Join-Path $repoDirectory $migration) -Raw -Encoding UTF8
        foreach ($batch in [regex]::Split($sql, '(?im)^\s*GO\s*(?:--[^\r\n]*)?$')) {
            if (![string]::IsNullOrWhiteSpace($batch)) {
                $command = $connection.CreateCommand()
                $command.CommandTimeout = 60
                $command.CommandText = $batch
                try { $command.ExecuteNonQuery() | Out-Null } finally { $command.Dispose() }
            }
        }
    }
    $connection.Close()

    $cloudflared = Join-Path $demoDirectory 'cloudflared.exe'
    $expectedHash = 'd0e5ea55d46d0d28e5b55029f5a960b08751594634eb75e43652aeeb0082bcba'
    if (!(Test-Path -LiteralPath $cloudflared)) {
        Write-Host 'Tai cloudflared tu ban phat hanh chinh thuc Cloudflare...'
        Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/cloudflare/cloudflared/releases/download/2026.12.0/cloudflared-windows-amd64.exe' -OutFile $cloudflared
    }
    if ((Get-FileHash -LiteralPath $cloudflared -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expectedHash) {
        throw 'File cloudflared khong khop SHA256 cua ban phat hanh. Khong chay file nay.'
    }

    $tunnelProcess = Start-Process -FilePath $cloudflared -ArgumentList @('tunnel', '--url', "http://127.0.0.1:$Port", '--protocol', 'http2', '--no-autoupdate') -WorkingDirectory $demoDirectory -WindowStyle Hidden -PassThru -RedirectStandardOutput $tunnelOutput -RedirectStandardError $tunnelLog
    $publicUrl = $null
    for ($attempt = 0; $attempt -lt 100; $attempt++) {
        if ($tunnelProcess.HasExited) { throw "Khong mo duoc HTTPS. Xem $tunnelLog" }
        if (Test-Path -LiteralPath $tunnelLog) {
            $tunnelText = Get-Content -LiteralPath $tunnelLog -Raw
            if (![string]::IsNullOrEmpty($tunnelText)) {
                $match = [regex]::Match($tunnelText, 'https://[a-z0-9-]+\.trycloudflare\.com')
                if ($match.Success) { $publicUrl = $match.Value; break }
            }
        }
        Start-Sleep -Milliseconds 300
    }
    if (!$publicUrl) { throw "Chua nhan duoc dia chi HTTPS. Xem $tunnelLog" }

    $variableNames = @('ASPNETCORE_ENVIRONMENT', 'DOTNET_ENVIRONMENT', 'ConnectionStrings__DefaultConnection')
    $savedEnvironment = @{}
    foreach ($name in $variableNames) { $savedEnvironment[$name] = [Environment]::GetEnvironmentVariable($name) }
    try {
        [Environment]::SetEnvironmentVariable('ASPNETCORE_ENVIRONMENT', 'Production', 'Process')
        [Environment]::SetEnvironmentVariable('DOTNET_ENVIRONMENT', 'Production', 'Process')
        [Environment]::SetEnvironmentVariable('ConnectionStrings__DefaultConnection', $ConnectionString, 'Process')
        $dll = Join-Path $siteDirectory 'DACN_Nhom2.dll'
        $allowedHosts = ([uri]$publicUrl).Host + ';localhost;127.0.0.1'
        $appProcess = Start-Process -FilePath 'dotnet' -ArgumentList @('"' + $dll + '"', '--urls', "http://127.0.0.1:$Port", '--DiningDemo=false', "--Attendance:PublicBaseUrl=$publicUrl", '--Attendance:UseLanAddressForLocalRequests=false', "--AllowedHosts=$allowedHosts") -WorkingDirectory $siteDirectory -WindowStyle Hidden -PassThru -RedirectStandardOutput $appLog -RedirectStandardError $appError
    } finally {
        foreach ($name in $variableNames) { [Environment]::SetEnvironmentVariable($name, $savedEnvironment[$name], 'Process') }
    }
    $ready = $false
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        if ($appProcess.HasExited) { throw "Web dung dot ngot. Xem $appLog va $appError" }
        try {
            $probe = Invoke-WebRequest -UseBasicParsing -Uri "http://127.0.0.1:$Port/Account/Login" -Headers @{'X-Forwarded-Proto'='https'} -TimeoutSec 2
            if ($probe.StatusCode -eq 200) { $ready = $true; break }
        } catch { Start-Sleep -Milliseconds 500 }
    }
    if (!$ready) { throw "Web chua san sang. Xem $appLog" }
    $state = @{
        Url = $publicUrl
        Database = $databaseName
        App = @{ Id = $appProcess.Id; StartTicks = $appProcess.StartTime.ToUniversalTime().Ticks }
        Tunnel = @{ Id = $tunnelProcess.Id; StartTicks = $tunnelProcess.StartTime.ToUniversalTime().Ticks }
    }
    $state | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $statePath -Encoding UTF8
    @("Dien thoai: $publicUrl/ChamCong/QuetQr", "May tinh tai quay: $publicUrl/ChamCong/ManHinhQr", 'Dung demo: chay DungDemoHTTPS.cmd') | Set-Content -LiteralPath (Join-Path $demoDirectory 'DIA_CHI_DIEN_THOAI.txt') -Encoding UTF8
    Write-Host ''
    Write-Host "DIEN THOAI: $publicUrl/ChamCong/QuetQr" -ForegroundColor Green
    Write-Host "TAI QUAY:   $publicUrl/ChamCong/ManHinhQr" -ForegroundColor Green
    Write-Host 'Demo tiep tuc chay nen. DungDemoHTTPS.cmd se tat dung hai tien trinh cua demo.'
    Write-Host 'URL thay doi moi lan tao tunnel. Can Internet va giu may tinh dang bat.'
    if (!$NoBrowser) { Start-Process "$publicUrl/ChamCong/ManHinhQr" }
} catch {
    if ($appProcess -and !$appProcess.HasExited) { Stop-Process -Id $appProcess.Id }
    if ($tunnelProcess -and !$tunnelProcess.HasExited) { Stop-Process -Id $tunnelProcess.Id }
    throw
} finally { $connection.Dispose() }
