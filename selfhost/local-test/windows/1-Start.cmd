@echo off
title JAM Vault test
cd /d "%~dp0"

docker info >nul 2>&1
if errorlevel 1 (
    echo Docker Desktop is not running.
    echo Open Docker Desktop, wait until it says "Engine running", then run this file again.
    pause
    exit /b 1
)

docker image inspect jam-vault-local-test:latest >nul 2>&1
if errorlevel 1 (
    echo Loading JAM Vault into Docker. This happens once and takes a few minutes...
    docker load -i jam-vault-image.tar.gz
    if errorlevel 1 goto failed
)

echo Starting JAM Vault. The first start also downloads Microsoft SQL Server...
docker compose up -d
if errorlevel 1 goto failed

echo Waiting for JAM Vault to be ready...
set /a tries=0
:wait
curl.exe -k -s -f -o nul https://localhost:8787/alive
if not errorlevel 1 goto ready
set /a tries+=1
if %tries% geq 120 goto failed
timeout /t 5 /nobreak >nul
goto wait

:ready
echo.
echo JAM Vault is ready at https://localhost:8787
echo Your browser will warn about the certificate. That is expected for this test:
echo select "Advanced", then "Continue to localhost (unsafe)".
start "" https://localhost:8787
pause
exit /b 0

:failed
echo.
echo JAM Vault did not start. The messages below help to find out why.
echo.
docker compose logs --tail 40 app
pause
exit /b 1
