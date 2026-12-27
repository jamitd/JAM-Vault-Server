@echo off
title JAM Vault test
cd /d "%~dp0"
echo Stopping JAM Vault. If it is in the middle of an update, this waits until that has finished...
docker exec jam-vault-updater jam-vault stop
if errorlevel 1 (
    echo JAM Vault could not be stopped. Is Docker Desktop running?
    pause
    exit /b 1
)
docker stop jam-vault-updater >nul
echo JAM Vault has stopped, and will not update until you start it again. Your test accounts are kept.
pause
