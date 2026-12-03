# IELTS 7.0 Journey - phan dung chung: kiem tra/cai dat phan mem, PostgreSQL, dependency. Dot-source tu start.ps1 / share.ps1.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$backend = Join-Path $root "backend"
$frontend = Join-Path $root "frontend"
$apiUrl = "http://localhost:5080/api/health"
$webUrl = "http://localhost:3000"

function Write-Step($msg) { Write-Host "==> $msg" -ForegroundColor Cyan }
function Test-Url($url) {
    try { (Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 3).StatusCode -lt 500 } catch { $false }
}
function Test-Port($port) {
    [bool](Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue)
}
function Stop-Port($port) {
    Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue |
        ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }
}

Write-Host ""
Write-Host "  IELTS 7.0 Journey" -ForegroundColor Magenta
Write-Host ""

# ---------- Tu cai dat cac phan mem con thieu (qua winget) ----------
function Update-PathFromRegistry {
    $m = [Environment]::GetEnvironmentVariable("Path", "Machine")
    $u = [Environment]::GetEnvironmentVariable("Path", "User")
    $env:Path = "$m;$u"
}
function Confirm-Install($what) {
    $ans = Read-Host "    Cai dat tu dong $what ngay bay gio? (Y/N)"
    return $ans -match '^(y|yes|c|co)$'
}
function Install-WithWinget($id, $what, [string]$override = $null) {
    if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
        Write-Host "    May chua co 'winget' (App Installer). Hay cai $what thu cong:" -ForegroundColor Red
        return $false
    }
    Write-Step "Dang cai $what (co the hien hop thoai xin quyen Administrator)..."
    $wingetArgs = @("install", "--id", $id, "-e", "--accept-source-agreements", "--accept-package-agreements", "--silent")
    if ($override) { $wingetArgs += @("--override", $override) }
    & winget @wingetArgs
    Update-PathFromRegistry
    return $true
}
function Test-DotnetSdk10 {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { return $false }
    return [bool]((& dotnet --list-sdks 2>$null) -match '^10\.')
}
function Test-Node20 {
    if (-not (Get-Command node -ErrorAction SilentlyContinue)) { return $false }
    $v = (& node --version) -replace '^v', ''
    return ([int]($v.Split('.')[0])) -ge 20
}

Write-Step "Kiem tra phan mem can thiet"
if (-not (Test-DotnetSdk10)) {
    Write-Host "    Thieu .NET 10 SDK." -ForegroundColor Yellow
    if ((Confirm-Install ".NET 10 SDK") -and (Install-WithWinget "Microsoft.DotNet.SDK.10" ".NET 10 SDK")) { }
    if (-not (Test-DotnetSdk10)) {
        Write-Host "    Chua co .NET 10 SDK. Tai tai: https://dotnet.microsoft.com/download/dotnet/10.0" -ForegroundColor Red
        exit 1
    }
}
if (-not (Test-Node20)) {
    Write-Host "    Thieu Node.js 20+ (hoac phien ban qua cu)." -ForegroundColor Yellow
    if ((Confirm-Install "Node.js LTS") -and (Install-WithWinget "OpenJS.NodeJS.LTS" "Node.js LTS")) { }
    if (-not (Test-Node20)) {
        Write-Host "    Chua co Node.js 20+. Tai tai: https://nodejs.org" -ForegroundColor Red
        exit 1
    }
}
Write-Host "    .NET $((& dotnet --version)) - Node $((& node --version))" -ForegroundColor Green

# 2. PostgreSQL
Write-Step "Kiem tra PostgreSQL"
$pg = Get-Service -Name "postgresql*" -ErrorAction SilentlyContinue | Select-Object -First 1
$installedByScript = $false
if (-not $pg) {
    Write-Host "    Chua co PostgreSQL." -ForegroundColor Yellow
    if (Confirm-Install "PostgreSQL 17 (tai khoan dev: postgres / postgres)") {
        $ok = Install-WithWinget "PostgreSQL.PostgreSQL.17" "PostgreSQL 17" "--mode unattended --unattendedmodeui none --superpassword postgres --servicename postgresql-17 --serverport 5432 --disable-components stackbuilder,pgAdmin"
        $installedByScript = $ok
        $pg = Get-Service -Name "postgresql*" -ErrorAction SilentlyContinue | Select-Object -First 1
    }
    if (-not $pg) {
        Write-Host "    Chua co PostgreSQL. Tai tai: https://www.postgresql.org/download/windows/ (dat mat khau 'postgres', cong 5432)" -ForegroundColor Red
        exit 1
    }
}
if ($pg.Status -ne "Running") {
    try { Start-Service $pg.Name; Write-Host "Da khoi dong $($pg.Name)" }
    catch {
        Write-Host "Can quyen Administrator de bat $($pg.Name). Hay chay start.bat bang 'Run as administrator' (chi lan nay)." -ForegroundColor Red
        exit 1
    }
}

# Kiem tra dang nhap PostgreSQL. Mac dinh postgres/postgres; neu may da co PostgreSQL voi mat khau khac,
# hoi mot lan va luu vao scripts\db.local (khong commit) roi truyen cho API qua bien moi truong.
$dbPassFile = Join-Path $PSScriptRoot "db.local"
$psql = Get-ChildItem "C:\Program Files\PostgreSQL\*\bin\psql.exe" -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
function Test-DbLogin($pass) {
    if (-not $psql) { return $true } # khong co psql de kiem tra: de API tu bao loi neu sai
    $env:PGPASSWORD = $pass
    & $psql.FullName -U postgres -h localhost -p 5432 -d postgres -tAc "select 1" 2>$null | Out-Null
    $ok = $LASTEXITCODE -eq 0
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    return $ok
}
$dbPass = if (Test-Path $dbPassFile) { (Get-Content $dbPassFile -Raw).Trim() } else { "postgres" }
if (-not (Test-DbLogin $dbPass)) {
    Write-Host "    Khong dang nhap duoc PostgreSQL voi tai khoan 'postgres'." -ForegroundColor Yellow
    for ($i = 0; $i -lt 3 -and -not (Test-DbLogin $dbPass); $i++) {
        $sec = Read-Host "    Nhap mat khau cua user 'postgres' tren may nay" -AsSecureString
        $dbPass = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec))
    }
    if (-not (Test-DbLogin $dbPass)) { Write-Host "    Sai mat khau PostgreSQL. Thu lai sau." -ForegroundColor Red; exit 1 }
    Set-Content -Path $dbPassFile -Value $dbPass -NoNewline
    Write-Host "    Da luu mat khau vao scripts\db.local (chi tren may nay)." -ForegroundColor Green
}
$connection = "Host=localhost;Port=5432;Database=ielts_journey;Username=postgres;Password=$dbPass"

# 3. Don cac tien trinh cu con giu cong
if (Test-Port 5080) { Write-Step "Dung API cu dang chay o cong 5080"; Stop-Port 5080 }
if (Test-Port 3000) { Write-Step "Dung web cu dang chay o cong 3000"; Stop-Port 3000 }

# 4. Cai dependency lan dau
if (-not (Test-Path (Join-Path $frontend "node_modules"))) {
    Write-Step "Cai dat thu vien frontend (lan dau, mat vai phut)"
    Push-Location $frontend; npm install; Pop-Location
}
if (-not (Test-Path (Join-Path $frontend ".env.local"))) {
    Copy-Item (Join-Path $frontend ".env.example") (Join-Path $frontend ".env.local")
}
