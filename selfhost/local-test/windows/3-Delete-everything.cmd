@echo off
title JAM Vault test
cd /d "%~dp0"
echo This deletes the JAM Vault test, with every test account and password in it.
choice /m "Delete everything"
if errorlevel 2 exit /b 0
docker compose down --volumes
docker image rm jam-vault-local-test:latest
echo Finished. You can now delete this folder.
pause
