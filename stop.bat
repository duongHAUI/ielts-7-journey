@echo off
title IELTS 7.0 Journey - Stop
echo Dang tat IELTS 7.0 Journey...
powershell -NoProfile -ExecutionPolicy Bypass -Command "foreach ($p in 5080,3000) { Get-NetTCPConnection -LocalPort $p -State Listen -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue } }; Get-Process cloudflared -ErrorAction SilentlyContinue | Stop-Process -Force"
echo Da tat API (5080), Web (3000) va link chia se.
timeout /t 3 >nul
