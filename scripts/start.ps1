# IELTS 7.0 Journey - khoi dong toan bo project (PostgreSQL + API + Web) roi mo trinh duyet.
. (Join-Path $PSScriptRoot 'common.ps1')

# 5. Khoi dong API va Web trong cua so rieng (dong cua so = tat dich vu)
Write-Step "Khoi dong API (http://localhost:5080)"
Start-Process powershell -ArgumentList "-NoExit", "-Command", "`$host.UI.RawUI.WindowTitle='IELTS API'; `$env:ConnectionStrings__Default='$connection'; Set-Location '$backend'; dotnet run --project src/Ielts.Api --launch-profile http" | Out-Null

Write-Step "Khoi dong Web (http://localhost:3000)"
Start-Process powershell -ArgumentList "-NoExit", "-Command", "`$host.UI.RawUI.WindowTitle='IELTS Web'; Set-Location '$frontend'; npm run dev -- -p 3000" | Out-Null

# 6. Cho san sang roi mo trinh duyet
Write-Step "Dang cho API va Web san sang..."
$deadline = (Get-Date).AddMinutes(4)
$apiOk = $false; $webOk = $false
while ((Get-Date) -lt $deadline -and -not ($apiOk -and $webOk)) {
    if (-not $apiOk) { $apiOk = Test-Url $apiUrl; if ($apiOk) { Write-Host "    API san sang" -ForegroundColor Green } }
    if (-not $webOk) { $webOk = Test-Url "$webUrl/login"; if ($webOk) { Write-Host "    Web san sang" -ForegroundColor Green } }
    Start-Sleep -Seconds 2
}

if ($apiOk -and $webOk) {
    Start-Process $webUrl
    Write-Host ""
    Write-Host "  Da mo $webUrl" -ForegroundColor Green
    Write-Host "  API docs: http://localhost:5080/docs"
    Write-Host "  Tat project: chay stop.bat hoac dong 2 cua so 'IELTS API' va 'IELTS Web'."
} else {
    Write-Host "Qua thoi gian cho. Xem loi trong cua so 'IELTS API' / 'IELTS Web'." -ForegroundColor Yellow
}
Write-Host ""
