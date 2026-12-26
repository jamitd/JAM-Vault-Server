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

docker container inspect jam-vault-updater >nul 2>&1
if not errorlevel 1 goto have_updater

echo Downloading the JAM Vault updater. This happens once...
docker run --rm -v /var/run/docker.sock:/var/run/docker.sock -v jam-vault-updater-state:/state UPDATER_IMAGE bootstrap
if errorlevel 1 goto failed

:have_updater
docker start jam-vault-updater >nul
if errorlevel 1 goto failed

echo Starting JAM Vault. The first time, this downloads about 1.5 GB and takes several minutes...
docker exec jam-vault-updater jam-vault start
if errorlevel 1 goto failed

set ADDRESS=
for /f %%A in ('docker exec jam-vault-updater jam-vault address') do set ADDRESS=%%A
if not defined ADDRESS goto failed

echo.
echo JAM Vault is ready at %ADDRESS%
echo.
echo Admin page: %ADDRESS%/admin   Sign in as admin@example.com
echo Test inbox: %ADDRESS%/inbox   Every email arrives here, with the Admin sign-in link
echo.
echo It now updates itself every night. If the laptop is off, it updates when Docker Desktop is next running.
echo.
echo Your browser will warn about the certificate. That is expected for this test:
echo select "Advanced", then "Continue to localhost (unsafe)".
start "" %ADDRESS%
pause
exit /b 0

:failed
echo.
echo JAM Vault did not start. Send a picture of this window. The last lines say what went wrong.
echo.
docker logs --tail 15 jam-vault-updater
pause
exit /b 1
