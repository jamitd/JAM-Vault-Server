@echo off
title JAM Vault test
cd /d "%~dp0"
docker compose stop
if errorlevel 1 (
    echo JAM Vault could not be stopped. Is Docker Desktop running?
) else (
    echo JAM Vault has stopped. Your test accounts are kept for next time.
)
pause
