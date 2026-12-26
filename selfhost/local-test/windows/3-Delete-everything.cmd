@echo off
title JAM Vault test
cd /d "%~dp0"
echo This deletes the JAM Vault test, with every test account and password in it.
choice /m "Delete everything"
if errorlevel 2 exit /b 0
docker compose down --volumes
for /f %%i in ('docker images --quiet jam-vault-local-test') do docker image rm --force %%i
echo Finished. You can now delete this folder.
pause
