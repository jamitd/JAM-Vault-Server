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

echo Starting the database. The first start also downloads Microsoft SQL Server...
docker compose up -d database
if errorlevel 1 goto failed

rem Windows sets aside blocks of ports for its own use, and they can change after a restart.
rem Try the port that worked last time first, then others that are far apart.
echo Starting JAM Vault...
set STARTED=
set LAST_PORT=
if exist port.txt set /p LAST_PORT=<port.txt
for %%P in (%LAST_PORT% 8787 9443 10443 18443 28443 38443 4443) do if not defined STARTED call :try_port %%P
if defined STARTED goto started
echo.
echo JAM Vault could not start on any of the ports it tried. Docker's last message was:
type start-error.txt
echo.
echo Restart the laptop and try again. If this happens again, send a picture of this window.
pause
exit /b 1

:started
del start-error.txt >nul 2>&1
>port.txt echo %JAM_VAULT_PORT%
set ADDRESS=https://localhost:%JAM_VAULT_PORT%

echo Waiting for JAM Vault to be ready. The first start takes a few minutes...
set /a tries=0
:wait
curl.exe -k -s -f -o nul %ADDRESS%/alive
if not errorlevel 1 goto ready
set /a tries+=1
if %tries% geq 120 goto failed
timeout /t 5 /nobreak >nul
goto wait

:ready
echo.
echo JAM Vault is ready at %ADDRESS%
echo.
echo Admin page: %ADDRESS%/admin   Sign in as admin@example.com
echo Test inbox: %ADDRESS%/inbox   Every email arrives here, with the Admin sign-in link
echo.
echo Your browser will warn about the certificate. That is expected for this test:
echo select "Advanced", then "Continue to localhost (unsafe)".
start "" %ADDRESS%
pause
exit /b 0

:failed
echo.
echo JAM Vault did not start. The messages below help to find out why.
echo.
docker compose logs --tail 40 app
pause
exit /b 1

:try_port
set JAM_VAULT_PORT=%1
docker compose up -d app >nul 2>start-error.txt
if errorlevel 1 (
    echo Port %1 could not be used. Trying another...
) else (
    set STARTED=yes
)
exit /b 0
