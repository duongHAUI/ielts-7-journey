# IELTS 7.0 Journey - chay ban production tren may nay va tao link cong khai tam thoi (Cloudflare Quick Tunnel)
# de gui nguoi khac test. May phai bat va giu cua so nay mo trong luc nguoi khac dung.
. (Join-Path $PSScriptRoot 'common.ps1')

# ---------- cloudflared ----------
Write-Step "Kiem tra cloudflared (tao duong link cong khai)"
if (-not (Get-Command cloudflared -ErrorAction SilentlyContinue)) {
    Write-Host "    Chua co cloudflared." -ForegroundColor Yellow
    if (Confirm-Install "cloudflared (Cloudflare Tunnel, mien phi)") { [void](Install-WithWinget "Cloudflare.cloudflared" "cloudflared") }
    if (-not (Get-Command cloudflared -ErrorAction SilentlyContinue)) {
        $guess = Get-ChildItem "C:\Program Files*\cloudflared\cloudflared.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($guess) { $env:Path += ";$($guess.DirectoryName)" }
    }
    if (-not (Get-Command cloudflared -ErrorAction SilentlyContinue)) {
        Write-Host "    Chua co cloudflared. Tai tai: https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/downloads/" -ForegroundColor Red
        exit 1
    }
}
Get-Process cloudflared -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

# ---------- build frontend (production: nhanh va on dinh hon dev) ----------
Write-Step "Build frontend ban production (1-2 phut)"
Push-Location $frontend
npm run build
$buildOk = $LASTEXITCODE -eq 0
Pop-Location
if (-not $buildOk) { Write-Host "    Build frontend that bai - xem loi o tren." -ForegroundColor Red; exit 1 }

# ---------- API + Web ----------
# Moi nguoi dung qua tunnel co the cung mot IP noi bo -> noi gioi han dang nhap/dang ky de khong chan nhau.
Write-Step "Khoi dong API (http://localhost:5080)"
Start-Process powershell -ArgumentList "-NoExit", "-Command", "`$host.UI.RawUI.WindowTitle='IELTS API (share)'; `$env:ConnectionStrings__Default='$connection'; `$env:RateLimits__AuthPerMinute='60'; Set-Location '$backend'; dotnet run --project src/Ielts.Api --launch-profile http" | Out-Null

Write-Step "Khoi dong Web production (http://localhost:3000)"
Start-Process powershell -ArgumentList "-NoExit", "-Command", "`$host.UI.RawUI.WindowTitle='IELTS Web (share)'; Set-Location '$frontend'; npm run start -- -p 3000" | Out-Null

Write-Step "Dang cho API va Web san sang..."
$deadline = (Get-Date).AddMinutes(4)
$apiOk = $false; $webOk = $false
while ((Get-Date) -lt $deadline -and -not ($apiOk -and $webOk)) {
    if (-not $apiOk) { $apiOk = Test-Url $apiUrl; if ($apiOk) { Write-Host "    API san sang" -ForegroundColor Green } }
    if (-not $webOk) { $webOk = Test-Url "$webUrl/login"; if ($webOk) { Write-Host "    Web san sang" -ForegroundColor Green } }
    Start-Sleep -Seconds 2
}
if (-not ($apiOk -and $webOk)) { Write-Host "Qua thoi gian cho. Xem loi trong cua so 'IELTS API (share)' / 'IELTS Web (share)'." -ForegroundColor Red; exit 1 }

# ---------- tunnel ----------
Write-Step "Tao duong link cong khai qua Cloudflare..."
$log = Join-Path $env:TEMP "ielts-tunnel.log"
Remove-Item $log -ErrorAction SilentlyContinue
$tunnel = Start-Process cloudflared -ArgumentList "tunnel", "--no-autoupdate", "--url", $webUrl, "--logfile", $log -WindowStyle Minimized -PassThru

$publicUrl = $null
$deadline = (Get-Date).AddSeconds(60)
while ((Get-Date) -lt $deadline -and -not $publicUrl) {
    Start-Sleep -Seconds 2
    if (Test-Path $log) {
        $m = Select-String -Path $log -Pattern 'https://[a-z0-9-]+\.trycloudflare\.com' -AllMatches | Select-Object -First 1
        if ($m) { $publicUrl = $m.Matches[0].Value }
    }
    if ($tunnel.HasExited) { break }
}
if (-not $publicUrl) {
    Write-Host "    Khong tao duoc link. Kiem tra ket noi Internet / tuong lua. Log: $log" -ForegroundColor Red
    exit 1
}

# Doi link thuc su truy cap duoc tu Internet (DNS cua tunnel moi co the mat vai giay)
for ($i = 0; $i -lt 15 -and -not (Test-Url "$publicUrl/login"); $i++) { Start-Sleep -Seconds 2 }

Set-Clipboard -Value $publicUrl -ErrorAction SilentlyContinue
Start-Process $publicUrl

Write-Host ""
Write-Host "  ============================================================" -ForegroundColor Green
Write-Host "   LINK GUI NGUOI KHAC TEST:" -ForegroundColor Green
Write-Host "   $publicUrl" -ForegroundColor White
Write-Host "   (da copy vao clipboard - Ctrl+V de dan)" -ForegroundColor Green
Write-Host "  ============================================================" -ForegroundColor Green
Write-Host ""
Write-Host "  Luu y:"
Write-Host "   - Giu may bat va KHONG dong cua so nay / 2 cua so 'IELTS ... (share)' trong luc nguoi khac test."
Write-Host "   - Link doi moi lan chay lai share.bat. Ai co link deu dang ky tai khoan duoc."
Write-Host "   - Du lieu nguoi test luu tren PostgreSQL cua may nay."
Write-Host ""
Write-Host "  Nhan Enter de TAT link va dung chia se..." -ForegroundColor Yellow
[void](Read-Host)
Stop-Process -Id $tunnel.Id -Force -ErrorAction SilentlyContinue
Stop-Port 3000; Stop-Port 5080
Write-Host "  Da tat link va dung API/Web." -ForegroundColor Green
